using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LazyTuiHub.Framework;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed partial class AudioStore
{
    private const int StableHashLength = 32;
    private const string ConnKey = "$cid";
    private const string ProvKey = "$prov";
    private const string ExtKey = "$ext";
    private const string RootParam = "$root";
    private const string TitleParam = "$title";
    private const string CodeParam = "$code";
    private const string CircleParam = "$circle";
    private const string ComposerParam = "$composer";
    private const string ReleaseDateParam = "$rdate";

    public async Task<AudioScanSummary> ScanOriginAsync(
        string? scannerId,
        string rootPath,
        string? label,
        CancellationToken token
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);

        var scanner = ResolveAudioScanner(scannerId);
        var scanned = await Task.Run(() => scanner.Scan(rootPath, token), token);
        var displayName = ResolveOriginLabel(label, scanned.RootPath);
        var timestamp = DateTimeOffset.UtcNow;
        var summary = db.TransactionScoped((conn, tx) => PersistAudioScan(conn, tx, scanned, displayName, timestamp));
        PublishAudioChanged("scan");
        return summary;
    }

    public async Task<(AudioOriginRecord Connection, int SyncedCount)> ConnectAccountAsync(
        string providerId,
        string secret,
        CancellationToken token
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);

        var provider = ResolveAccountProvider(providerId);
        if (provider.UsesToken && string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException($"{provider.CredentialLabel} is required.", nameof(secret));

        var identity = await provider.IdentifyAsync(http, secret, token);
        var encrypted = provider.UsesToken ? Protector(provider.Id, identity.Id).Protect(secret) : string.Empty;
        var label = string.IsNullOrWhiteSpace(identity.Label) ? identity.Id : identity.Label;

        var connId = db.TransactionScoped(
            (conn, tx) =>
                SaveConnectionRow(
                    conn,
                    tx,
                    provider.Id,
                    identity.Id,
                    local: false,
                    rootPath: string.Empty,
                    label: label,
                    credential: encrypted,
                    syncedAt: null
                )
        );
        return await SyncConnectionAsync(connId, token);
    }

    public async Task<(AudioOriginRecord Connection, int SyncedCount)> SyncConnectionAsync(
        string connectionId,
        CancellationToken token
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);

        var row = FetchConnectionRow(connectionId) ?? throw new KeyNotFoundException("Audio connection not found.");
        if (row.Local)
        {
            var scan = await ScanOriginAsync(row.Provider, row.RootPath, row.Label, token);
            return (scan.Origin, scan.WorksAffected);
        }

        var provider = ResolveAccountProvider(row.Provider);
        var secret = UnprotectConnectionSecret(row, provider);
        var remoteWorks = await provider.LibraryAsync(http, row.ExternalId, secret, token);
        var syncedCount = db.TransactionScoped(
            (conn, tx) => PersistAccountWorks(conn, tx, row, remoteWorks, DateTimeOffset.UtcNow)
        );
        PublishAudioChanged("sync_connection");
        var refreshed = FetchConnections().Single(c => string.Equals(c.Id, connectionId, StringComparison.Ordinal));
        return (refreshed, syncedCount);
    }

    private string UnprotectConnectionSecret(AudioConnectionRow row, AudioAccountProvider provider)
    {
        var plaintext = string.IsNullOrEmpty(row.Credential)
            ? string.Empty
            : Protector(row.Provider, row.ExternalId).Unprotect(row.Credential);
        if (provider.UsesToken && string.IsNullOrEmpty(plaintext))
            throw new InvalidOperationException($"Account {row.Label} is disconnected. Reconnect to sync.");
        return plaintext;
    }

    public AudioOriginRecord DisconnectConnection(string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);

        var updatedRows = db.TransactionScoped(
            (conn, tx) =>
                ExecuteNonQuery(
                    conn,
                    tx,
                    $"UPDATE {connTbl} SET credential = '' WHERE account = {AccountKey} AND id = {ConnKey}",
                    (ConnKey, connectionId)
                )
        );
        if (updatedRows == 0)
            throw new KeyNotFoundException("Audio connection not found.");
        PublishAudioChanged("disconnect_connection");
        return FetchConnections().Single(c => string.Equals(c.Id, connectionId, StringComparison.Ordinal));
    }

    public void RemoveOrigin(string originId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originId);
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);

        var removed = db.TransactionScoped(
            (conn, tx) =>
            {
                ExecuteNonQuery(
                    conn,
                    tx,
                    $"DELETE FROM {obsTbl} WHERE account = {AccountKey} AND connection_id = {ConnKey}",
                    (ConnKey, originId)
                );
                return ExecuteNonQuery(
                    conn,
                    tx,
                    $"DELETE FROM {connTbl} WHERE account = {AccountKey} AND id = {ConnKey}",
                    (ConnKey, originId)
                );
            }
        );

        if (removed == 0)
            throw new KeyNotFoundException("Audio folder origin does not exist.");
        PublishAudioChanged("remove_origin");
    }

    private IAudioScanner ResolveAudioScanner(string? scannerId)
    {
        var key = string.IsNullOrWhiteSpace(scannerId)
            ? AudioWorkScanner.DiscoverScanner
            : scannerId.Trim().ToLowerInvariant();
        return scannerList.FirstOrDefault(s => string.Equals(s.Id, key, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown audio scanner '{key}'.", nameof(scannerId));
    }

    private AudioAccountProvider ResolveAccountProvider(string providerId) =>
        accountProviderList.FirstOrDefault(p =>
            string.Equals(p.Id, providerId.Trim(), StringComparison.OrdinalIgnoreCase)
        ) ?? throw new InvalidOperationException($"Enable the '{providerId}' plugin to connect this audio account.");

    private static string ResolveOriginLabel(string? label, string rootPath)
    {
        if (!string.IsNullOrWhiteSpace(label))
            return label.Trim();
        var leaf = Path.GetFileName(rootPath);
        return string.IsNullOrWhiteSpace(leaf) ? rootPath : leaf;
    }

    private int ExecuteNonQuery(
        SqliteConnection conn,
        SqliteTransaction tx,
        string sql,
        params (string Name, object? Value)[] values
    )
    {
        using var command = Cmd(conn, tx, sql, values);
        return command.ExecuteNonQuery();
    }

    private AudioScanSummary PersistAudioScan(
        SqliteConnection conn,
        SqliteTransaction tx,
        AudioScanBatch batch,
        string label,
        DateTimeOffset syncedAt
    )
    {
        var externalKey = Environment.MachineName + "/" + batch.RootPath;
        var connId = SaveConnectionRow(
            conn,
            tx,
            batch.ScannerId,
            externalKey,
            local: true,
            rootPath: batch.RootPath,
            label: label,
            credential: string.Empty,
            syncedAt: syncedAt
        );
        ExecuteNonQuery(
            conn,
            tx,
            $"UPDATE {obsTbl} SET present = 0 WHERE account = {AccountKey} AND connection_id = {ConnKey}",
            (ConnKey, connId)
        );

        var totalTracks = 0;
        var createdIso = syncedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

        foreach (var work in batch.Works)
        {
            var fingerprint = ComputeWorkFingerprint(work);
            var workId = ResolveLocalWorkId(conn, tx, connId, work, fingerprint);
            if (workId is null)
                workId = InsertScannedWorkRow(conn, tx, work, fingerprint, createdIso);
            else
                MergeScannedWorkRow(conn, tx, workId, work, fingerprint);

            UpsertObservationRow(
                conn,
                tx,
                connId,
                evidenceKey: work.RootPath,
                workId: workId,
                local: true,
                provider: work.Provider,
                externalId: work.ExternalId,
                rootPath: work.RootPath,
                status: "local"
            );

            ClearWorkChildren(conn, tx, workId);
            var attachmentIds = InsertWorkAttachments(conn, tx, workId, work.Attachments);
            totalTracks += InsertWorkTracks(conn, tx, workId, work.Tracks, attachmentIds);
        }

        var presentWorks = CountConnectionWorks(conn, tx, connId);
        var origin = new AudioOriginRecord(
            connId,
            batch.ScannerId,
            batch.RootPath,
            label,
            syncedAt,
            presentWorks,
            Local: true,
            Connected: true,
            ExternalId: externalKey
        );
        return new AudioScanSummary(origin, batch.Works.Count, totalTracks, batch.UnreadablePaths);
    }

    private int PersistAccountWorks(
        SqliteConnection conn,
        SqliteTransaction tx,
        AudioConnectionRow row,
        IReadOnlyList<PlatformAudioWork> works,
        DateTimeOffset syncedAt
    )
    {
        ExecuteNonQuery(
            conn,
            tx,
            $"UPDATE {obsTbl} SET present = 0 WHERE account = {AccountKey} AND connection_id = {ConnKey}",
            (ConnKey, row.Id)
        );

        var createdIso = syncedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        var syncedWorkIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var remote in works)
        {
            var evidenceKey = $"{row.Provider}:{remote.ExternalId}";
            var workId = LookupWorkByEvidence(conn, tx, row.Id, evidenceKey)
                ?? LookupWorkByProviderKey(conn, tx, row.Provider, remote.ExternalId);
            if (workId is null)
                workId = InsertOnlineWorkRow(conn, tx, row.Provider, remote, createdIso);
            else
                MergeOnlineWorkRow(conn, tx, workId, remote);

            UpsertObservationRow(
                conn,
                tx,
                row.Id,
                evidenceKey: evidenceKey,
                workId: workId,
                local: false,
                provider: row.Provider,
                externalId: remote.ExternalId,
                rootPath: remote.SourceUri ?? string.Empty,
                status: string.IsNullOrWhiteSpace(remote.Status) ? "Collected" : remote.Status
            );
            syncedWorkIds.Add(workId);
        }

        ExecuteNonQuery(
            conn,
            tx,
            $"UPDATE {connTbl} SET last_synced = $synced WHERE account = {AccountKey} AND id = {ConnKey}",
            ("$synced", createdIso),
            (ConnKey, row.Id)
        );
        return syncedWorkIds.Count;
    }

    private string? ResolveLocalWorkId(
        SqliteConnection conn,
        SqliteTransaction tx,
        string connectionId,
        ScannedAudioWork work,
        string fingerprint
    )
    {
        var byEvidence = LookupWorkByEvidence(conn, tx, connectionId, work.RootPath);
        if (byEvidence is not null)
            return byEvidence;

        using (
            var byRoot = Cmd(
                conn,
                tx,
                $"SELECT work_id FROM {obsTbl} WHERE account = {AccountKey} AND local = 1 AND root_path = $root LIMIT 1",
                (RootParam, work.RootPath)
            )
        )
        {
            if (byRoot.ExecuteScalar() is string existingRoot)
                return existingRoot;
        }

        if (!string.IsNullOrWhiteSpace(work.Provider) && !string.IsNullOrWhiteSpace(work.ExternalId))
        {
            var byExt = LookupWorkByProviderKey(conn, tx, work.Provider, work.ExternalId);
            if (byExt is not null)
                return byExt;
        }

        if (!string.IsNullOrEmpty(fingerprint))
        {
            using var byFp = Cmd(
                conn,
                tx,
                $"SELECT id FROM {worksTbl} WHERE account = {AccountKey} AND fingerprint = $fp LIMIT 1",
                ("$fp", fingerprint)
            );
            if (byFp.ExecuteScalar() is string existingFp)
                return existingFp;
        }

        return null;
    }

    private string? LookupWorkByEvidence(
        SqliteConnection conn,
        SqliteTransaction tx,
        string connectionId,
        string evidenceKey
    )
    {
        using var cmd = Cmd(
            conn,
            tx,
            $"SELECT work_id FROM {obsTbl} WHERE account = {AccountKey} AND connection_id = {ConnKey} AND evidence_key = $ev LIMIT 1",
            (ConnKey, connectionId),
            ("$ev", evidenceKey)
        );
        return cmd.ExecuteScalar() as string;
    }

    private string? LookupWorkByProviderKey(
        SqliteConnection conn,
        SqliteTransaction tx,
        string provider,
        string externalId
    )
    {
        using (
            var fromSources = Cmd(
                conn,
                tx,
                $"SELECT work_id FROM {sourcesTbl} WHERE account = {AccountKey} AND provider_id = {ProvKey} AND external_id = {ExtKey} LIMIT 1",
                (ProvKey, provider),
                (ExtKey, externalId)
            )
        )
        {
            if (fromSources.ExecuteScalar() is string found)
                return found;
        }

        using var fromObs = Cmd(
            conn,
            tx,
            $"SELECT work_id FROM {obsTbl} WHERE account = {AccountKey} AND provider = {ProvKey} AND external_id = {ExtKey} LIMIT 1",
            (ProvKey, provider),
            (ExtKey, externalId)
        );
        return fromObs.ExecuteScalar() as string;
    }

    private string InsertScannedWorkRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        ScannedAudioWork work,
        string fingerprint,
        string createdIso
    )
    {
        var workId = Guid.NewGuid().ToString("N");
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            INSERT INTO {worksTbl}(
                account, id, fingerprint, category, title, alt_title, release_code, circle, composer,
                voice_actors, release_date, tags, game_id, game_title, preferred_variant, cover_path, created_at
            )
            VALUES (
                {AccountKey}, $id, $fp, $cat, $title, $alt, $code, $circle, $composer,
                $vas, $rdate, $tags, $gid, $gtitle, $pref, $cover, $created
            )
            """,
            ("$id", workId),
            ("$fp", fingerprint),
            ("$cat", string.IsNullOrWhiteSpace(work.Category) ? AudioWorkScanner.DefaultCategory : work.Category),
            (TitleParam, work.Title),
            ("$alt", work.AltTitle),
            (CodeParam, work.ReleaseCode),
            (CircleParam, work.Circle),
            (ComposerParam, work.Composer),
            ("$vas", JsonSerializer.Serialize(NormalizeDistinct(work.VoiceActors))),
            (ReleaseDateParam, work.ReleaseDate),
            ("$tags", JsonSerializer.Serialize(NormalizeDistinct(work.Tags))),
            ("$gid", work.GameId),
            ("$gtitle", work.GameTitle),
            ("$pref", work.PreferredVariant),
            ("$cover", work.CoverPath),
            ("$created", createdIso)
        );
        return workId;
    }

    private void MergeScannedWorkRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        string workId,
        ScannedAudioWork work,
        string fingerprint
    )
    {
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            UPDATE {worksTbl}
            SET fingerprint = CASE WHEN $fp <> '' THEN $fp ELSE fingerprint END,
                category = CASE WHEN category = '' OR category = 'Audio' THEN CASE WHEN $cat <> '' THEN $cat ELSE category END ELSE category END,
                alt_title = CASE WHEN alt_title = '' THEN $alt ELSE alt_title END,
                release_code = CASE WHEN release_code = '' THEN $code ELSE release_code END,
                circle = CASE WHEN circle = '' THEN $circle ELSE circle END,
                composer = CASE WHEN composer = '' THEN $composer ELSE composer END,
                release_date = CASE WHEN release_date = '' THEN $rdate ELSE release_date END,
                game_id = CASE WHEN game_id = '' THEN $gid ELSE game_id END,
                game_title = CASE WHEN game_title = '' THEN $gtitle ELSE game_title END,
                cover_path = CASE WHEN $cover <> '' THEN $cover ELSE cover_path END,
                preferred_variant = CASE WHEN preferred_variant = '' OR preferred_variant = 'default' THEN $pref ELSE preferred_variant END
            WHERE account = {AccountKey} AND id = {WorkKey}
            """,
            ("$fp", fingerprint),
            ("$cat", work.Category),
            ("$alt", work.AltTitle),
            (CodeParam, work.ReleaseCode),
            (CircleParam, work.Circle),
            (ComposerParam, work.Composer),
            (ReleaseDateParam, work.ReleaseDate),
            ("$gid", work.GameId),
            ("$gtitle", work.GameTitle),
            ("$cover", work.CoverPath),
            ("$pref", work.PreferredVariant),
            (WorkKey, workId)
        );
    }

    private string InsertOnlineWorkRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        string provider,
        PlatformAudioWork remote,
        string createdIso
    )
    {
        var workId = Guid.NewGuid().ToString("N");
        var title = string.IsNullOrWhiteSpace(remote.Title) ? $"{provider} #{remote.ExternalId}" : remote.Title;
        var category = string.IsNullOrWhiteSpace(remote.Category) ? AudioWorkScanner.DefaultCategory : remote.Category;
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            INSERT INTO {worksTbl}(
                account, id, fingerprint, category, title, alt_title, release_code, circle, composer,
                voice_actors, release_date, tags, game_id, game_title, preferred_variant, cover_path, created_at
            )
            VALUES (
                {AccountKey}, $id, '', $cat, $title, $alt, $code, $circle, $composer,
                '[]', $rdate, $tags, '', '', 'default', '', $created
            )
            """,
            ("$id", workId),
            ("$cat", category),
            (TitleParam, title),
            ("$alt", remote.AltTitle ?? string.Empty),
            (CodeParam, remote.ReleaseCode ?? string.Empty),
            (CircleParam, remote.Circle ?? string.Empty),
            (ComposerParam, remote.Composer ?? string.Empty),
            (ReleaseDateParam, remote.ReleaseDate ?? string.Empty),
            ("$tags", JsonSerializer.Serialize(NormalizeDistinct(remote.Tags))),
            ("$created", createdIso)
        );
        return workId;
    }

    private void MergeOnlineWorkRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        string workId,
        PlatformAudioWork remote
    )
    {
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            UPDATE {worksTbl}
            SET alt_title = CASE WHEN alt_title = '' THEN $alt ELSE alt_title END,
                release_code = CASE WHEN release_code = '' THEN $code ELSE release_code END,
                circle = CASE WHEN circle = '' THEN $circle ELSE circle END,
                composer = CASE WHEN composer = '' THEN $composer ELSE composer END,
                release_date = CASE WHEN release_date = '' THEN $rdate ELSE release_date END
            WHERE account = {AccountKey} AND id = {WorkKey}
            """,
            ("$alt", remote.AltTitle ?? string.Empty),
            (CodeParam, remote.ReleaseCode ?? string.Empty),
            (CircleParam, remote.Circle ?? string.Empty),
            (ComposerParam, remote.Composer ?? string.Empty),
            (ReleaseDateParam, remote.ReleaseDate ?? string.Empty),
            (WorkKey, workId)
        );
    }

    private void UpsertObservationRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        string connectionId,
        string evidenceKey,
        string workId,
        bool local,
        string provider,
        string externalId,
        string rootPath,
        string status
    )
    {
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            INSERT INTO {obsTbl}(
                account, connection_id, evidence_key, work_id, local, provider, external_id, root_path, status, present
            )
            VALUES ({AccountKey}, {ConnKey}, $ev, {WorkKey}, $local, {ProvKey}, {ExtKey}, $root, $status, 1)
            ON CONFLICT(account, connection_id, evidence_key) DO UPDATE SET
                work_id = excluded.work_id,
                provider = excluded.provider,
                external_id = excluded.external_id,
                root_path = excluded.root_path,
                status = excluded.status,
                present = 1
            """,
            (ConnKey, connectionId),
            ("$ev", evidenceKey),
            (WorkKey, workId),
            ("$local", local ? 1 : 0),
            (ProvKey, provider),
            (ExtKey, externalId),
            (RootParam, rootPath),
            ("$status", status)
        );
    }

    private void ClearWorkChildren(SqliteConnection conn, SqliteTransaction tx, string workId)
    {
        ExecuteNonQuery(
            conn,
            tx,
            $"DELETE FROM {tracksTbl} WHERE account = {AccountKey} AND work_id = {WorkKey}",
            (WorkKey, workId)
        );
        ExecuteNonQuery(
            conn,
            tx,
            $"DELETE FROM {attachTbl} WHERE account = {AccountKey} AND work_id = {WorkKey}",
            (WorkKey, workId)
        );
    }

    private Dictionary<string, string> InsertWorkAttachments(
        SqliteConnection conn,
        SqliteTransaction tx,
        string workId,
        IReadOnlyList<ScannedAudioAttachment> attachments
    )
    {
        var attachmentIdsByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attachment in attachments)
        {
            var baseKey = $"att|{workId}|{attachment.Kind}|{Path.GetFileName(attachment.FilePath)}";
            var attId = StableId(seen.Add(baseKey) ? baseKey : $"{baseKey}|{attachment.FilePath}");
            attachmentIdsByPath[attachment.FilePath] = attId;
            ExecuteNonQuery(
                conn,
                tx,
                $"""
                INSERT INTO {attachTbl}(account, id, work_id, kind, title, format, track_id, size_bytes, file_path)
                VALUES ({AccountKey}, $id, {WorkKey}, $kind, $title, $format, '', $size, $path)
                """,
                ("$id", attId),
                (WorkKey, workId),
                ("$kind", attachment.Kind),
                (TitleParam, attachment.Title),
                ("$format", attachment.Format),
                ("$size", attachment.SizeBytes),
                ("$path", attachment.FilePath)
            );
        }
        return attachmentIdsByPath;
    }

    private int InsertWorkTracks(
        SqliteConnection conn,
        SqliteTransaction tx,
        string workId,
        IReadOnlyList<ScannedAudioTrack> tracks,
        Dictionary<string, string> attachmentIdsByPath
    )
    {
        var count = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            var fileName = Path.GetFileName(track.FilePath);
            var rawKey = string.Create(
                CultureInfo.InvariantCulture,
                $"trk|{workId}|{track.VariantKey}|{track.DiscNumber}|{track.TrackNumber}|{fileName}|{track.StartOffsetMs}"
            );
            var trackId = StableId(seen.Add(rawKey) ? rawKey : $"{rawKey}|{track.FilePath}");
            var scriptId = track.MatchedScriptPath is not null
                ? attachmentIdsByPath.GetValueOrDefault(track.MatchedScriptPath) ?? string.Empty
                : string.Empty;

            ExecuteNonQuery(
                conn,
                tx,
                $"""
                INSERT INTO {tracksTbl}(
                    account, id, work_id, variant_key, disc_number, track_number, title, artist,
                    format, bitrate_kbps, sample_rate_hz, lossless, duration_ms, is_cue_virtual,
                    start_offset_ms, end_offset_ms, file_path, script_attachment_id
                )
                VALUES (
                    {AccountKey}, $id, {WorkKey}, $variant, $disc, $num, $title, $artist,
                    $format, $bitrate, $sampleRate, $lossless, $duration, $isCue,
                    $startMs, $endMs, $path, $scriptId
                )
                """,
                ("$id", trackId),
                (WorkKey, workId),
                ("$variant", track.VariantKey),
                ("$disc", track.DiscNumber),
                ("$num", track.TrackNumber),
                (TitleParam, track.Title),
                ("$artist", track.Artist),
                ("$format", track.Format),
                ("$bitrate", track.BitrateKbps),
                ("$sampleRate", track.SampleRateHz),
                ("$lossless", track.Lossless ? 1 : 0),
                ("$duration", track.DurationMs),
                ("$isCue", track.IsCueVirtual ? 1 : 0),
                ("$startMs", track.StartOffsetMs),
                ("$endMs", track.EndOffsetMs),
                ("$path", track.FilePath),
                ("$scriptId", scriptId)
            );
            count++;

            if (!string.IsNullOrEmpty(scriptId))
            {
                ExecuteNonQuery(
                    conn,
                    tx,
                    $"UPDATE {attachTbl} SET track_id = $tid WHERE account = {AccountKey} AND id = $aid AND track_id = ''",
                    ("$tid", trackId),
                    ("$aid", scriptId)
                );
            }
        }
        return count;
    }

    private int CountConnectionWorks(SqliteConnection conn, SqliteTransaction tx, string connectionId)
    {
        using var countCmd = Cmd(
            conn,
            tx,
            $"SELECT COUNT(*) FROM {obsTbl} WHERE account = {AccountKey} AND connection_id = {ConnKey} AND present = 1",
            (ConnKey, connectionId)
        );
        return Convert.ToInt32(countCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private AudioConnectionRow? FetchConnectionRow(string connectionId)
    {
        using var conn = db.OpenScoped();
        using var cmd = Cmd(
            conn,
            null,
            $"SELECT id, provider, external_id, local, root_path, label, credential FROM {connTbl} WHERE account = {AccountKey} AND id = {ConnKey}",
            (ConnKey, connectionId)
        );
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadConnectionRow(reader) : null;
    }

    private static AudioConnectionRow ReadConnectionRow(SqliteDataReader reader)
    {
        var id = reader.GetString(reader.GetOrdinal("id"));
        var provider = reader.GetString(reader.GetOrdinal("provider"));
        var externalId = reader.GetString(reader.GetOrdinal("external_id"));
        var isLocal = reader.GetInt64(reader.GetOrdinal("local")) != 0;
        var rootPath = reader.GetString(reader.GetOrdinal("root_path"));
        var label = reader.GetString(reader.GetOrdinal("label"));
        var credential = reader.GetString(reader.GetOrdinal("credential"));
        return new AudioConnectionRow(id, provider, externalId, isLocal, rootPath, label, credential);
    }

    private string SaveConnectionRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        string provider,
        string externalId,
        bool local,
        string rootPath,
        string label,
        string credential,
        DateTimeOffset? syncedAt
    )
    {
        var iso = syncedAt?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        using (
            var find = Cmd(
                conn,
                tx,
                $"SELECT id FROM {connTbl} WHERE account = {AccountKey} AND provider = {ProvKey} AND external_id = {ExtKey}",
                (ProvKey, provider),
                (ExtKey, externalId)
            )
        )
        {
            if (find.ExecuteScalar() is string existing)
            {
                ExecuteNonQuery(
                    conn,
                    tx,
                    $"""
                    UPDATE {connTbl}
                    SET label = $label,
                        root_path = $root,
                        credential = CASE WHEN $cred <> '' THEN $cred ELSE credential END,
                        last_synced = COALESCE($synced, last_synced)
                    WHERE account = {AccountKey} AND id = $id
                    """,
                    ("$label", label),
                    (RootParam, rootPath),
                    ("$cred", credential),
                    ("$synced", iso),
                    ("$id", existing)
                );
                return existing;
            }
        }

        var id = Guid.NewGuid().ToString("N");
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            INSERT INTO {connTbl}(account, id, provider, external_id, local, root_path, label, credential, last_synced)
            VALUES ({AccountKey}, $id, {ProvKey}, {ExtKey}, $local, $root, $label, $cred, $synced)
            """,
            ("$id", id),
            (ProvKey, provider),
            (ExtKey, externalId),
            ("$local", local ? 1 : 0),
            (RootParam, rootPath),
            ("$label", label),
            ("$cred", credential),
            ("$synced", iso)
        );
        return id;
    }

    private static string ComputeWorkFingerprint(ScannedAudioWork work)
    {
        var sb = new StringBuilder();
        foreach (
            var track in work
                .Tracks.OrderBy(t => t.VariantKey, StringComparer.Ordinal)
                .ThenBy(t => t.DiscNumber)
                .ThenBy(t => t.TrackNumber)
                .ThenBy(t => t.StartOffsetMs)
        )
        {
            sb.Append(track.VariantKey)
                .Append('|')
                .Append(track.DiscNumber.ToString(CultureInfo.InvariantCulture))
                .Append('|')
                .Append(track.TrackNumber.ToString(CultureInfo.InvariantCulture))
                .Append('|')
                .Append(track.Format)
                .Append('|')
                .Append(track.DurationMs.ToString(CultureInfo.InvariantCulture))
                .Append('|')
                .Append(Path.GetFileName(track.FilePath))
                .Append('\n');
        }
        return sb.Length == 0 ? string.Empty : StableId(sb.ToString());
    }

    private static string StableId(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(hash)[..StableHashLength];
    }

    private sealed record AudioConnectionRow(
        string Id,
        string Provider,
        string ExternalId,
        bool Local,
        string RootPath,
        string Label,
        string Credential
    );
}
