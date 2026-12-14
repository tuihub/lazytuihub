using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Framework;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed partial class AudioStore
{
    private const int MinWorkRating = 0;
    private const int MaxWorkRating = 5;
    private const string WorkNotFoundMessage = "Audio work not found.";

    public AudioWorkRecord EditWork(
        string workId,
        string? title = null,
        string? altTitle = null,
        string? category = null,
        string? releaseCode = null,
        string? circle = null,
        string? composer = null,
        string? releaseDate = null,
        bool updateVoiceActors = false,
        IReadOnlyList<string>? voiceActors = null,
        bool updateTags = false,
        IReadOnlyList<string>? tags = null,
        bool? favorite = null,
        int? rating = null,
        string? preferredVariant = null,
        string? notes = null,
        bool updateGameLink = false,
        string? gameId = null,
        string? gameTitle = null
    )
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, workId);
        ValidateWorkRating(rating);

        var updated = db.TransactionScoped(
            (conn, tx) =>
            {
                var current = LoadSingleWork(conn, tx, workId) ?? throw new KeyNotFoundException(WorkNotFoundMessage);
                var fields = new WorkEditFields(
                    Title: TrimOrKeep(title, current.Title, keepWhenBlank: true),
                    AltTitle: TrimOrKeep(altTitle, current.AltTitle),
                    Category: TrimOrKeep(category, current.Category, keepWhenBlank: true),
                    ReleaseCode: TrimOrKeep(releaseCode, current.ReleaseCode),
                    Circle: TrimOrKeep(circle, current.Circle),
                    Composer: TrimOrKeep(composer, current.Composer),
                    ReleaseDate: TrimOrKeep(releaseDate, current.ReleaseDate),
                    VoiceActors: updateVoiceActors ? NormalizeDistinct(voiceActors) : current.VoiceActors,
                    Tags: updateTags ? NormalizeDistinct(tags) : current.Tags,
                    Favorite: favorite ?? current.Favorite,
                    Rating: rating ?? current.Rating,
                    PreferredVariant: TrimOrKeep(preferredVariant, current.PreferredVariant, keepWhenBlank: true),
                    Notes: TrimOrKeep(notes, current.Notes),
                    GameId: updateGameLink ? (gameId ?? string.Empty).Trim() : current.GameId,
                    GameTitle: updateGameLink ? (gameTitle ?? string.Empty).Trim() : current.GameTitle
                );
                ApplyWorkEdit(conn, tx, workId, fields);
                SaveWorkOverrides(
                    conn,
                    tx,
                    workId,
                    fields,
                    title,
                    altTitle,
                    category,
                    releaseCode,
                    circle,
                    composer,
                    releaseDate,
                    updateVoiceActors,
                    updateTags,
                    notes,
                    updateGameLink
                );
                return LoadSingleWork(conn, tx, workId)!;
            }
        );

        PublishAudioChanged("edit");
        return updated;
    }

    public AudioProgressRecord RecordProgress(
        string workId,
        string trackId,
        string? variantKey,
        long positionMs,
        bool completed
    )
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, workId);
        ArgumentException.ThrowIfNullOrWhiteSpace(trackId);

        var clampedMs = Math.Max(0L, positionMs);
        var now = DateTimeOffset.UtcNow;
        var iso = now.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

        var (work, record, becameCompleted) = db.TransactionScoped(
            (conn, tx) =>
            {
                var existingWork = LoadSingleWork(conn, tx, workId)
                    ?? throw new KeyNotFoundException(WorkNotFoundMessage);
                var prevCompleted = existingWork.Progress?.Completed == true;
                var resolvedVariant = string.IsNullOrWhiteSpace(variantKey)
                    ? existingWork
                        .Tracks.FirstOrDefault(t => string.Equals(t.Id, trackId, StringComparison.Ordinal))
                        ?.VariantKey
                        ?? existingWork.PreferredVariant
                    : variantKey.Trim();

                ExecuteNonQuery(
                    conn,
                    tx,
                    $"""
                    INSERT INTO {progressTbl}(account, work_id, track_id, variant_key, position_ms, completed, last_played_at)
                    VALUES ({AccountKey}, {WorkKey}, $tid, $variant, $pos, $done, $played)
                    ON CONFLICT(account, work_id) DO UPDATE SET
                        track_id = excluded.track_id,
                        variant_key = excluded.variant_key,
                        position_ms = excluded.position_ms,
                        completed = excluded.completed,
                        last_played_at = excluded.last_played_at
                    """,
                    (WorkKey, workId),
                    ("$tid", trackId),
                    ("$variant", resolvedVariant),
                    ("$pos", clampedMs),
                    ("$done", completed ? 1 : 0),
                    ("$played", iso)
                );

                var saved = new AudioProgressRecord(workId, trackId, resolvedVariant, clampedMs, completed, now);
                return (existingWork, saved, completed && !prevCompleted);
            }
        );

        PublishAudioChanged("progress");
        if (becameCompleted)
            TrySyncCalendarCompletion(work, now);
        return record;
    }

    public AudioImportedEntry ImportCatalogEntry(AudioCatalogMetadata metadata, string? targetWorkId)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        if (!string.IsNullOrWhiteSpace(targetWorkId))
            db.Require(Collection, AccessMode.Read | AccessMode.Write, targetWorkId);
        else
            db.Require(Collection, AccessMode.Read | AccessMode.Write);

        var now = DateTimeOffset.UtcNow;
        var iso = now.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        var resolved = db.TransactionScoped(
            (conn, tx) =>
            {
                var workId = targetWorkId;
                if (string.IsNullOrWhiteSpace(workId))
                {
                    workId = LookupWorkByProviderKey(conn, tx, metadata.ProviderId, metadata.ExternalId)
                        ?? InsertCatalogWorkRow(conn, tx, metadata, iso);
                }
                else if (LoadSingleWork(conn, tx, workId) is null)
                {
                    throw new KeyNotFoundException(WorkNotFoundMessage);
                }

                ExecuteNonQuery(
                    conn,
                    tx,
                    $"""
                    INSERT INTO {sourcesTbl}(account, work_id, provider_id, external_id, metadata, imported_at)
                    VALUES ({AccountKey}, {WorkKey}, {ProvKey}, {ExtKey}, $meta, $imported)
                    ON CONFLICT(account, work_id, provider_id) DO UPDATE SET
                        external_id = excluded.external_id,
                        metadata = excluded.metadata,
                        imported_at = excluded.imported_at
                    """,
                    (WorkKey, workId),
                    (ProvKey, metadata.ProviderId),
                    (ExtKey, metadata.ExternalId),
                    ("$meta", JsonSerializer.Serialize(metadata)),
                    ("$imported", iso)
                );
                return LoadSingleWork(conn, tx, workId)!;
            }
        );

        PublishAudioChanged("link_catalog");
        return new AudioImportedEntry(resolved.Id, resolved.Title);
    }

    public Task<AudioCatalogMetadata[]> SearchCatalogAsync(string providerId, string query, CancellationToken token)
    {
        db.Require(Collection, AccessMode.Read);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        var catalog = FindCatalog(providerId);
        var trimmed = query.Trim();
        return workflows is { } executor
            ? new AudioProviderOperations(catalog.ProviderId, executor).SearchAsync(trimmed, token)
            : catalog.SearchAsync(trimmed, token);
    }

    public async Task<AudioWorkRecord> LinkCatalogAsync(
        string workId,
        string providerId,
        string externalId,
        CancellationToken token
    )
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, workId);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);

        var catalog = FindCatalog(providerId);
        await DispatchCatalogImportAsync(catalog, externalId.Trim(), workId, token);
        return InspectWork(workId);
    }

    private async Task DispatchCatalogImportAsync(
        IAudioCatalog catalog,
        string externalId,
        string workId,
        CancellationToken token
    )
    {
        if (workflows is { } executor)
        {
            await new AudioProviderOperations(catalog.ProviderId, executor).ImportAsync(externalId, token, workId);
            return;
        }
        var snapshot = await catalog.LookupAsync(externalId, token);
        ImportCatalogEntry(snapshot, workId);
    }

    public AudioWorkRecord UnlinkCatalog(string workId, string providerId, string? externalId = null)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, workId);
        var updated = db.TransactionScoped(
            (conn, tx) =>
            {
                _ = LoadSingleWork(conn, tx, workId) ?? throw new KeyNotFoundException(WorkNotFoundMessage);
                if (string.IsNullOrWhiteSpace(externalId))
                {
                    ExecuteNonQuery(
                        conn,
                        tx,
                        $"DELETE FROM {sourcesTbl} WHERE account = {AccountKey} AND work_id = {WorkKey} AND provider_id = {ProvKey}",
                        (WorkKey, workId),
                        (ProvKey, providerId)
                    );
                }
                else
                {
                    ExecuteNonQuery(
                        conn,
                        tx,
                        $"DELETE FROM {sourcesTbl} WHERE account = {AccountKey} AND work_id = {WorkKey} AND provider_id = {ProvKey} AND external_id = {ExtKey}",
                        (WorkKey, workId),
                        (ProvKey, providerId),
                        (ExtKey, externalId)
                    );
                }
                return LoadSingleWork(conn, tx, workId)!;
            }
        );

        PublishAudioChanged("unlink_catalog");
        return updated;
    }

    public async Task<(AudioWorkRecord Work, int LinkedCount)> FillWorkAsync(string workId, CancellationToken token)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, workId);
        var current = InspectWork(workId);
        var linkedProviders = new HashSet<string>(
            current.CatalogLinks.Select(c => c.ProviderId),
            StringComparer.OrdinalIgnoreCase
        );
        var available = catalogList
            .Where(c => c.IsAvailable)
            .ToDictionary(c => c.ProviderId, StringComparer.OrdinalIgnoreCase);

        var linkedCount = 0;

        var directAnchors = (current.Observations ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o.Provider) && !string.IsNullOrWhiteSpace(o.ExternalId))
            .GroupBy(o => o.Provider, StringComparer.OrdinalIgnoreCase);

        foreach (var group in directAnchors)
        {
            if (linkedProviders.Contains(group.Key) || !available.TryGetValue(group.Key, out var catalog))
                continue;
            var ids = group.Select(o => o.ExternalId).Distinct(StringComparer.Ordinal).ToArray();
            if (ids.Length != 1)
                continue;
            await LinkCatalogAsync(workId, catalog.ProviderId, ids[0], token);
            linkedProviders.Add(catalog.ProviderId);
            linkedCount++;
        }

        if (!string.IsNullOrWhiteSpace(current.ReleaseCode))
        {
            foreach (
                var providerId in available
                    .Values.Where(c => c.SupportsCodeLookup)
                    .Select(c => c.ProviderId)
                    .Where(id => !linkedProviders.Contains(id))
            )
            {
                var hits = await SearchCatalogAsync(providerId, "catno:" + current.ReleaseCode, token);
                var distinctIds = hits.Select(h => h.ExternalId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (distinctIds.Length != 1)
                    continue;
                await LinkCatalogAsync(workId, providerId, distinctIds[0], token);
                linkedProviders.Add(providerId);
                linkedCount++;
            }
        }

        return (InspectWork(workId), linkedCount);
    }

    public AudioPlaylistRecord SavePlaylist(
        string? playlistId,
        string name,
        string? description,
        IReadOnlyList<string> trackIds
    )
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trimmedName = name.Trim();
        var trimmedDesc = (description ?? string.Empty).Trim();
        var orderedTracks = (trackIds ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var now = DateTimeOffset.UtcNow;
        var iso = now.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

        var saved = db.TransactionScoped(
            (conn, tx) =>
            {
                var id = string.IsNullOrWhiteSpace(playlistId) ? Guid.NewGuid().ToString("N") : playlistId.Trim();
                ExecuteNonQuery(
                    conn,
                    tx,
                    $"""
                    INSERT INTO {playlistsTbl}(account, id, name, description, track_ids, updated_at)
                    VALUES ({AccountKey}, $id, $name, $desc, $tracks, $updated)
                    ON CONFLICT(account, id) DO UPDATE SET
                        name = excluded.name,
                        description = excluded.description,
                        track_ids = excluded.track_ids,
                        updated_at = excluded.updated_at
                    """,
                    ("$id", id),
                    ("$name", trimmedName),
                    ("$desc", trimmedDesc),
                    ("$tracks", JsonSerializer.Serialize(orderedTracks)),
                    ("$updated", iso)
                );
                return new AudioPlaylistRecord(id, trimmedName, trimmedDesc, orderedTracks, now);
            }
        );

        PublishAudioChanged("save_playlist");
        return saved;
    }

    public void RemovePlaylist(string playlistId)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(playlistId);

        var deleted = db.TransactionScoped(
            (conn, tx) =>
                ExecuteNonQuery(
                    conn,
                    tx,
                    $"DELETE FROM {playlistsTbl} WHERE account = {AccountKey} AND id = $pid",
                    ("$pid", playlistId)
                )
        );
        if (deleted == 0)
            throw new KeyNotFoundException("Audio playlist not found.");
        PublishAudioChanged("remove_playlist");
    }

    private string InsertCatalogWorkRow(
        SqliteConnection conn,
        SqliteTransaction tx,
        AudioCatalogMetadata metadata,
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
                {AccountKey}, $id, '', $cat, $title, $alt, $code, $circle, $composer,
                $vas, $rdate, $tags, '', '', 'default', '', $created
            )
            """,
            ("$id", workId),
            (
                "$cat",
                string.IsNullOrWhiteSpace(metadata.Category) ? AudioWorkScanner.DefaultCategory : metadata.Category
            ),
            ("$title", metadata.Title),
            ("$alt", metadata.AltTitle ?? string.Empty),
            ("$code", metadata.ReleaseCode ?? string.Empty),
            ("$circle", metadata.Circle ?? string.Empty),
            ("$composer", metadata.Composer ?? string.Empty),
            ("$vas", JsonSerializer.Serialize(NormalizeDistinct(metadata.VoiceActors))),
            ("$rdate", metadata.ReleaseDate ?? string.Empty),
            ("$tags", JsonSerializer.Serialize(NormalizeDistinct(metadata.Tags))),
            ("$created", createdIso)
        );
        return workId;
    }

    private void ApplyWorkEdit(SqliteConnection conn, SqliteTransaction tx, string workId, WorkEditFields fields)
    {
        ExecuteNonQuery(
            conn,
            tx,
            $"""
            UPDATE {worksTbl}
            SET title = $title,
                alt_title = $alt,
                category = $category,
                release_code = $code,
                circle = $circle,
                composer = $composer,
                release_date = $rdate,
                voice_actors = $vas,
                tags = $tags,
                favorite = $fav,
                rating = $rating,
                preferred_variant = $pref,
                notes = $notes,
                game_id = $gid,
                game_title = $gtitle
            WHERE account = {AccountKey} AND id = {WorkKey}
            """,
            ("$title", fields.Title),
            ("$alt", fields.AltTitle),
            ("$category", fields.Category),
            ("$code", fields.ReleaseCode),
            ("$circle", fields.Circle),
            ("$composer", fields.Composer),
            ("$rdate", fields.ReleaseDate),
            ("$vas", JsonSerializer.Serialize(fields.VoiceActors)),
            ("$tags", JsonSerializer.Serialize(fields.Tags)),
            ("$fav", fields.Favorite ? 1 : 0),
            ("$rating", fields.Rating),
            ("$pref", fields.PreferredVariant),
            ("$notes", fields.Notes),
            ("$gid", fields.GameId),
            ("$gtitle", fields.GameTitle),
            (WorkKey, workId)
        );
    }

    private void SaveWorkOverrides(
        SqliteConnection conn,
        SqliteTransaction tx,
        string workId,
        WorkEditFields fields,
        string? title,
        string? altTitle,
        string? category,
        string? releaseCode,
        string? circle,
        string? composer,
        string? releaseDate,
        bool updateVoiceActors,
        bool updateTags,
        string? notes,
        bool updateGameLink
    )
    {
        var pairs = new List<(string Field, string Json)>();
        if (!string.IsNullOrWhiteSpace(title))
            pairs.Add((TitleCol, JsonSerializer.Serialize(fields.Title)));
        if (altTitle is not null)
            pairs.Add(("alt_title", JsonSerializer.Serialize(fields.AltTitle)));
        if (!string.IsNullOrWhiteSpace(category))
            pairs.Add(("category", JsonSerializer.Serialize(fields.Category)));
        if (releaseCode is not null)
            pairs.Add(("release_code", JsonSerializer.Serialize(fields.ReleaseCode)));
        if (circle is not null)
            pairs.Add(("circle", JsonSerializer.Serialize(fields.Circle)));
        if (composer is not null)
            pairs.Add(("composer", JsonSerializer.Serialize(fields.Composer)));
        if (releaseDate is not null)
            pairs.Add(("release_date", JsonSerializer.Serialize(fields.ReleaseDate)));
        if (updateVoiceActors)
            pairs.Add(("voice_actors", JsonSerializer.Serialize(fields.VoiceActors)));
        if (updateTags)
            pairs.Add(("tags", JsonSerializer.Serialize(fields.Tags)));
        if (notes is not null)
            pairs.Add(("notes", JsonSerializer.Serialize(fields.Notes)));
        if (updateGameLink)
            pairs.Add(("game", JsonSerializer.Serialize(new AudioGameLinkOverride(fields.GameId, fields.GameTitle))));

        foreach (var (field, json) in pairs)
        {
            ExecuteNonQuery(
                conn,
                tx,
                $"""
                INSERT INTO {overridesTbl}(account, work_id, field, value_json)
                VALUES ({AccountKey}, {WorkKey}, $field, $val)
                ON CONFLICT(account, work_id, field) DO UPDATE SET value_json = excluded.value_json
                """,
                (WorkKey, workId),
                ("$field", field),
                ("$val", json)
            );
        }
    }

    private IAudioCatalog FindCatalog(string providerId)
    {
        var catalog = catalogList.FirstOrDefault(c =>
            string.Equals(c.ProviderId, providerId.Trim(), StringComparison.OrdinalIgnoreCase)
        );
        if (catalog is null)
            throw new InvalidOperationException($"Audio catalog provider '{providerId}' is not active.");
        if (!catalog.IsAvailable)
            throw new InvalidOperationException(catalog.StatusDetail);
        return catalog;
    }

    private static string TrimOrKeep(string? input, string fallback, bool keepWhenBlank = false)
    {
        if (input is null)
            return fallback;
        var trimmed = input.Trim();
        return keepWhenBlank && string.IsNullOrEmpty(trimmed) ? fallback : trimmed;
    }

    private static void ValidateWorkRating(int? rating)
    {
        if (rating is < MinWorkRating or > MaxWorkRating)
            throw new ArgumentOutOfRangeException(nameof(rating), "Rating must be between 0 and 5.");
    }

    private static string[] NormalizeDistinct(IReadOnlyList<string>? values) =>
        (values ?? [])
            .Select(v => v.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private sealed record WorkEditFields(
        string Title,
        string AltTitle,
        string Category,
        string ReleaseCode,
        string Circle,
        string Composer,
        string ReleaseDate,
        string[] VoiceActors,
        string[] Tags,
        bool Favorite,
        int Rating,
        string PreferredVariant,
        string Notes,
        string GameId,
        string GameTitle
    );
}
