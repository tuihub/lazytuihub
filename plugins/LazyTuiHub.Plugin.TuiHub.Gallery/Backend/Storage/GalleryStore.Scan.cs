using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Framework;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed partial class GalleryStore
{
    private const string ConnectionIdParam = "$connectionId";
    private const string CapturedParam = "$captured";
    private const string ProviderParam = "$provider";
    private const string ExternalIdParam = "$externalId";

    public async Task<GalleryScanSummary> ScanOriginAsync(
        string? scannerId,
        string rootPath,
        string? label,
        CancellationToken token
    )
    {
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        var scanner = ResolveScanner(scannerId);
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        var knownFiles = LoadKnownObservations(scanner.Id, fullRoot);
        var batch = await Task.Run(() => scanner.Scan(fullRoot, knownFiles, token), token);
        var now = DateTimeOffset.UtcNow;
        var resolvedLabel = string.IsNullOrWhiteSpace(label) ? Path.GetFileName(batch.RootPath) : label.Trim();
        if (string.IsNullOrWhiteSpace(resolvedLabel))
            resolvedLabel = batch.RootPath;

        var summary = db.TransactionScoped(
            (connection, transaction) => PersistScanBatch(connection, transaction, batch, resolvedLabel, now)
        );
        InvalidateAccountPalettes();
        NotifyChanged("scan");
        TrySyncCalendarFootprint();
        return summary;
    }

    public async Task<(GalleryOriginRecord Connection, int SyncedCount)> ConnectAccountAsync(
        string providerId,
        string secret,
        CancellationToken token
    )
    {
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);

        var provider = ResolveAccountProvider(providerId);
        if (provider.UsesToken && string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException($"{provider.CredentialLabel} is required.", nameof(secret));

        var identity = await provider.IdentifyAsync(http, secret, token);
        var encrypted = provider.UsesToken ? Protector(provider.Id, identity.Id).Protect(secret) : string.Empty;

        var connectionId = db.TransactionScoped(
            (connection, transaction) =>
                UpsertConnection(
                    connection,
                    transaction,
                    provider.Id,
                    identity.Id,
                    local: false,
                    rootPath: string.Empty,
                    label: string.IsNullOrWhiteSpace(identity.Label) ? identity.Id : identity.Label,
                    credential: encrypted,
                    syncedAt: null
                )
        );

        var (syncedConn, count) = await SyncConnectionAsync(connectionId, token);
        return (syncedConn, count);
    }

    public async Task<(GalleryOriginRecord Connection, int SyncedCount)> SyncConnectionAsync(
        string connectionId,
        CancellationToken token
    )
    {
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        var row = LoadConnectionRow(connectionId) ?? throw new KeyNotFoundException("Gallery connection not found.");
        if (row.Local)
        {
            var scan = await ScanOriginAsync(row.Provider, row.RootPath, row.Label, token);
            return (scan.Origin, scan.ItemsAffected);
        }

        var provider = ResolveAccountProvider(row.Provider);
        var secret = !string.IsNullOrEmpty(row.Credential)
            ? Protector(row.Provider, row.ExternalId).Unprotect(row.Credential)
            : string.Empty;
        if (provider.UsesToken && string.IsNullOrEmpty(secret))
            throw new InvalidOperationException($"Account {row.Label} is disconnected. Reconnect to sync.");

        var remoteItems = await provider.LibraryAsync(http, row.ExternalId, secret, token);
        var now = DateTimeOffset.UtcNow;
        var syncedCount = db.TransactionScoped(
            (connection, transaction) => PersistAccountItems(connection, transaction, row, remoteItems, now)
        );
        NotifyChanged("sync_connection");
        TrySyncCalendarFootprint();
        var updated = LoadConnections().Single(c => string.Equals(c.Id, connectionId, StringComparison.Ordinal));
        return (updated, syncedCount);
    }

    public GalleryOriginRecord DisconnectConnection(string connectionId)
    {
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        db.TransactionScoped(
            (connection, transaction) =>
            {
                using var cmd = Command(
                    connection,
                    transaction,
                    $"UPDATE {connectionsTable} SET credential = '' WHERE account = {AccountParam} AND id = {ConnectionIdParam}",
                    (ConnectionIdParam, connectionId)
                );
                if (cmd.ExecuteNonQuery() == 0)
                    throw new KeyNotFoundException("Gallery connection not found.");
            }
        );

        NotifyChanged("disconnect_connection");
        return LoadConnections().Single(c => string.Equals(c.Id, connectionId, StringComparison.Ordinal));
    }

    public void RemoveOrigin(string originId)
    {
        db.Require(OriginsCollection, AccessMode.Read | AccessMode.Write);
        ArgumentException.ThrowIfNullOrWhiteSpace(originId);

        db.TransactionScoped(
            (connection, transaction) =>
            {
                using (
                    var deleteObs = Command(
                        connection,
                        transaction,
                        $"DELETE FROM {observationsTable} WHERE account = {AccountParam} AND connection_id = {ConnectionIdParam}",
                        (ConnectionIdParam, originId)
                    )
                )
                    deleteObs.ExecuteNonQuery();

                using var deleteConn = Command(
                    connection,
                    transaction,
                    $"DELETE FROM {connectionsTable} WHERE account = {AccountParam} AND id = {ConnectionIdParam}",
                    (ConnectionIdParam, originId)
                );
                if (deleteConn.ExecuteNonQuery() == 0)
                    throw new KeyNotFoundException("Gallery folder origin does not exist.");
            }
        );

        NotifyChanged("remove_origin");
    }

    private IGalleryScanner ResolveScanner(string? scannerId)
    {
        var requested = string.IsNullOrWhiteSpace(scannerId)
            ? GalleryScanner.DiscoverScanner
            : scannerId.Trim().ToLowerInvariant();
        return registeredScanners.FirstOrDefault(s =>
            string.Equals(s.Id, requested, StringComparison.OrdinalIgnoreCase)
        ) ?? throw new ArgumentException($"Unknown gallery scanner '{requested}'.", nameof(scannerId));
    }

    private GalleryAccountProvider ResolveAccountProvider(string providerId) =>
        registeredAccountProviders.FirstOrDefault(p =>
            string.Equals(p.Id, providerId.Trim(), StringComparison.OrdinalIgnoreCase)
        ) ?? throw new InvalidOperationException($"Enable the '{providerId}' plugin to connect this gallery account.");

    private GalleryScanSummary PersistScanBatch(
        SqliteConnection connection,
        SqliteTransaction transaction,
        GalleryScanBatch batch,
        string label,
        DateTimeOffset syncedAt
    )
    {
        var externalKey = Environment.MachineName + "/" + batch.RootPath;
        var connectionId = UpsertConnection(
            connection,
            transaction,
            batch.ScannerId,
            externalKey,
            local: true,
            rootPath: batch.RootPath,
            label: label,
            credential: string.Empty,
            syncedAt: syncedAt
        );

        using (
            var markAbsent = Command(
                connection,
                transaction,
                $"UPDATE {observationsTable} SET present = 0 WHERE account = {AccountParam} AND connection_id = {ConnectionIdParam}",
                (ConnectionIdParam, connectionId)
            )
        )
            markAbsent.ExecuteNonQuery();

        var deviceName = Environment.MachineName;
        var affectedItems = new HashSet<string>(StringComparer.Ordinal);

        foreach (var group in batch.Groups)
        {
            var itemId = PersistScannedGroup(connection, transaction, connectionId, deviceName, group, syncedAt);
            affectedItems.Add(itemId);
        }

        var presentCount = CountPresentObservations(connection, transaction, connectionId);
        var origin = new GalleryOriginRecord(
            connectionId,
            batch.ScannerId,
            batch.RootPath,
            label,
            syncedAt,
            presentCount,
            Local: true,
            Connected: true,
            ExternalId: externalKey
        );
        return new GalleryScanSummary(origin, batch.ScannedFiles, affectedItems.Count, batch.UnreadablePaths);
    }

    private string PersistScannedGroup(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string connectionId,
        string deviceName,
        GalleryScannedGroup group,
        DateTimeOffset syncedAt
    )
    {
        var existingBySha = LookupAssetsBySha256(
            connection,
            transaction,
            group.Pages.Select(p => p.Image.Sha256).ToArray()
        );

        var targetItemId = ResolveLocalGroupTargetItem(connection, transaction, group, existingBySha);
        var hintText = FormatExternalHint(group.Provider, group.ExternalId);
        if (targetItemId is null)
        {
            targetItemId = InsertItem(
                connection,
                transaction,
                group.Category,
                group.Title,
                group.Creator,
                group.SourceUri,
                group.GameId,
                group.GameTitle,
                hintText,
                group.Tags,
                group.CapturedAt,
                syncedAt
            );
        }
        else
        {
            FillBlankItemFields(
                connection,
                transaction,
                targetItemId,
                group.Category,
                group.Creator,
                group.SourceUri,
                group.GameId,
                group.GameTitle,
                hintText,
                group.Tags,
                group.CapturedAt
            );
        }

        var nextPageIndex = NextPageIndexForItem(connection, transaction, targetItemId);
        foreach (var page in group.Pages)
        {
            string assetId;
            if (existingBySha.TryGetValue(page.Image.Sha256, out var existingAsset))
            {
                assetId = existingAsset.AssetId;
                UpdateAssetMetadataIfNeeded(connection, transaction, assetId, page);
            }
            else
            {
                assetId = InsertAsset(connection, transaction, targetItemId, nextPageIndex++, page);
                existingBySha[page.Image.Sha256] = new ExistingAssetRef(assetId, targetItemId);
            }

            UpsertLocalObservation(connection, transaction, connectionId, targetItemId, assetId, deviceName, page);
        }

        return targetItemId;
    }

    private int PersistAccountItems(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ConnectionRow connRow,
        IReadOnlyList<PlatformGalleryItem> items,
        DateTimeOffset syncedAt
    )
    {
        using (
            var markAbsent = Command(
                connection,
                transaction,
                $"UPDATE {observationsTable} SET present = 0 WHERE account = {AccountParam} AND connection_id = {ConnectionIdParam}",
                (ConnectionIdParam, connRow.Id)
            )
        )
            markAbsent.ExecuteNonQuery();

        var syncedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var remote in items)
        {
            var normalizedMd5 = NormalizeHash(remote.ContentMd5);
            var targetItemId = ResolveOnlineItemTarget(connection, transaction, connRow, remote, normalizedMd5);
            var hintText = FormatExternalHint(connRow.Provider, remote.ExternalId);
            var category = string.IsNullOrWhiteSpace(remote.Category)
                ? GalleryScanner.DefaultCategory
                : remote.Category;
            var sourceUri = remote.SourceUri ?? string.Empty;
            if (targetItemId is null)
            {
                targetItemId = InsertItem(
                    connection,
                    transaction,
                    category,
                    string.IsNullOrWhiteSpace(remote.Title) ? $"{connRow.Provider} #{remote.ExternalId}" : remote.Title,
                    remote.Creator ?? string.Empty,
                    sourceUri,
                    gameId: string.Empty,
                    gameTitle: string.Empty,
                    externalHint: hintText,
                    tags: remote.Tags ?? [],
                    capturedAt: remote.CapturedAt,
                    createdAt: syncedAt
                );
            }
            else
            {
                FillBlankItemFields(
                    connection,
                    transaction,
                    targetItemId,
                    category,
                    remote.Creator ?? string.Empty,
                    sourceUri,
                    gameId: string.Empty,
                    gameTitle: string.Empty,
                    externalHint: hintText,
                    incomingTags: remote.Tags ?? [],
                    capturedAt: remote.CapturedAt
                );
            }

            UpsertOnlineObservation(connection, transaction, connRow, targetItemId, remote, normalizedMd5);
            syncedIds.Add(targetItemId);
        }

        using var updateSync = Command(
            connection,
            transaction,
            $"UPDATE {connectionsTable} SET last_synced = $synced WHERE account = {AccountParam} AND id = {ConnectionIdParam}",
            ("$synced", syncedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)),
            (ConnectionIdParam, connRow.Id)
        );
        updateSync.ExecuteNonQuery();
        return syncedIds.Count;
    }

    private string? ResolveLocalGroupTargetItem(
        SqliteConnection connection,
        SqliteTransaction transaction,
        GalleryScannedGroup group,
        Dictionary<string, ExistingAssetRef> existingBySha
    )
    {
        var bySha = group
            .Pages.Select(p => existingBySha.GetValueOrDefault(p.Image.Sha256)?.ItemId)
            .FirstOrDefault(id => id is not null);
        if (bySha is not null)
            return bySha;

        foreach (var page in group.Pages)
        {
            var md5 = NormalizeHash(page.Image.Md5);
            if (md5.Length == 0)
                continue;
            var byMd5 = LookupItemByMd5(connection, transaction, md5);
            if (byMd5 is not null)
                return byMd5;
        }

        if (!string.IsNullOrWhiteSpace(group.Provider) && !string.IsNullOrWhiteSpace(group.ExternalId))
            return LookupItemByExternalKey(
                connection,
                transaction,
                group.Provider,
                group.ExternalId,
                includeLocalObservations: false
            );

        return null;
    }

    private string? ResolveOnlineItemTarget(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ConnectionRow connRow,
        PlatformGalleryItem remote,
        string normalizedMd5
    )
    {
        var evidenceKey = $"{connRow.Provider}:{remote.ExternalId}";
        using (
            var byEvidence = Command(
                connection,
                transaction,
                $"""
                SELECT item_id FROM {observationsTable}
                WHERE account = {AccountParam} AND connection_id = {ConnectionIdParam} AND evidence_key = $evidence
                LIMIT 1
                """,
                (ConnectionIdParam, connRow.Id),
                ("$evidence", evidenceKey)
            )
        )
        {
            if (byEvidence.ExecuteScalar() is string existing)
                return existing;
        }

        var byProvider = LookupItemByExternalKey(connection, transaction, connRow.Provider, remote.ExternalId);
        if (byProvider is not null)
            return byProvider;

        return normalizedMd5.Length > 0 ? LookupItemByMd5(connection, transaction, normalizedMd5) : null;
    }

    private string? LookupItemByMd5(SqliteConnection connection, SqliteTransaction transaction, string md5)
    {
        using (
            var fromAssets = Command(
                connection,
                transaction,
                $"SELECT item_id FROM {assetsTable} WHERE account = {AccountParam} AND md5 = $md5 LIMIT 1",
                ("$md5", md5)
            )
        )
        {
            if (fromAssets.ExecuteScalar() is string assetItem)
                return assetItem;
        }

        using var fromObs = Command(
            connection,
            transaction,
            $"SELECT item_id FROM {observationsTable} WHERE account = {AccountParam} AND content_md5 = $md5 LIMIT 1",
            ("$md5", md5)
        );
        return fromObs.ExecuteScalar() as string;
    }

    private string? LookupItemByExternalKey(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string provider,
        string externalId,
        bool includeLocalObservations = true
    )
    {
        using (
            var fromSources = Command(
                connection,
                transaction,
                $"""
                SELECT item_id FROM {sourcesTable}
                WHERE account = {AccountParam} AND provider = {ProviderParam} AND external_id = {ExternalIdParam}
                LIMIT 1
                """,
                (ProviderParam, provider),
                (ExternalIdParam, externalId)
            )
        )
        {
            if (fromSources.ExecuteScalar() is string sourceItem)
                return sourceItem;
        }

        var localFilter = includeLocalObservations ? string.Empty : " AND asset_id = ''";
        using var fromObs = Command(
            connection,
            transaction,
            $"""
            SELECT item_id FROM {observationsTable}
            WHERE account = {AccountParam} AND provider = {ProviderParam} AND external_id = {ExternalIdParam}{localFilter}
            LIMIT 1
            """,
            (ProviderParam, provider),
            (ExternalIdParam, externalId)
        );
        return fromObs.ExecuteScalar() as string;
    }

    private ConnectionRow? LoadConnectionRow(string connectionId)
    {
        using var connection = db.OpenScoped();
        using var command = Command(
            connection,
            null,
            $"""
            SELECT id, provider, external_id, local, root_path, label, credential
            FROM {connectionsTable}
            WHERE account = {AccountParam} AND id = {ConnectionIdParam}
            """,
            (ConnectionIdParam, connectionId)
        );
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        return new ConnectionRow(
            Id: reader.GetString(reader.GetOrdinal("id")),
            Provider: reader.GetString(reader.GetOrdinal("provider")),
            ExternalId: reader.GetString(reader.GetOrdinal("external_id")),
            Local: reader.GetInt64(reader.GetOrdinal("local")) != 0,
            RootPath: reader.GetString(reader.GetOrdinal("root_path")),
            Label: reader.GetString(reader.GetOrdinal("label")),
            Credential: reader.GetString(reader.GetOrdinal("credential"))
        );
    }

    private string UpsertConnection(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string provider,
        string externalId,
        bool local,
        string rootPath,
        string label,
        string credential,
        DateTimeOffset? syncedAt
    )
    {
        var syncedIso = FormatOptionalTimestamp(syncedAt);
        using (
            var find = Command(
                connection,
                transaction,
                $"""
                SELECT id FROM {connectionsTable}
                WHERE account = {AccountParam} AND provider = {ProviderParam} AND external_id = {ExternalIdParam}
                """,
                (ProviderParam, provider),
                (ExternalIdParam, externalId)
            )
        )
        {
            if (find.ExecuteScalar() is string existingId)
            {
                using var update = Command(
                    connection,
                    transaction,
                    $"""
                    UPDATE {connectionsTable}
                    SET label = $label,
                        root_path = $root,
                        credential = CASE WHEN $cred <> '' THEN $cred ELSE credential END,
                        last_synced = COALESCE($synced, last_synced)
                    WHERE account = {AccountParam} AND id = $id
                    """,
                    ("$label", label),
                    ("$root", rootPath),
                    ("$cred", credential),
                    ("$synced", syncedIso),
                    ("$id", existingId)
                );
                update.ExecuteNonQuery();
                return existingId;
            }
        }

        var newId = Guid.NewGuid().ToString("N");
        using var insert = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {connectionsTable}(
                account, id, provider, external_id, local, root_path, label, credential, last_synced
            )
            VALUES ({AccountParam}, $id, {ProviderParam}, {ExternalIdParam}, $local, $root, $label, $cred, $synced)
            """,
            ("$id", newId),
            (ProviderParam, provider),
            (ExternalIdParam, externalId),
            ("$local", local ? 1 : 0),
            ("$root", rootPath),
            ("$label", label),
            ("$cred", credential),
            ("$synced", syncedIso)
        );
        insert.ExecuteNonQuery();
        return newId;
    }

    private Dictionary<string, ExistingAssetRef> LookupAssetsBySha256(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string[] hashes
    )
    {
        var map = new Dictionary<string, ExistingAssetRef>(StringComparer.Ordinal);
        foreach (var hash in hashes.Distinct(StringComparer.Ordinal))
        {
            using var command = Command(
                connection,
                transaction,
                $"SELECT id, item_id FROM {assetsTable} WHERE account = {AccountParam} AND sha256 = $sha",
                ("$sha", hash)
            );
            using var reader = command.ExecuteReader();
            if (reader.Read())
                map[hash] = new ExistingAssetRef(reader.GetString(0), reader.GetString(1));
        }
        return map;
    }

    private string InsertItem(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string category,
        string title,
        string creator,
        string sourceUri,
        string gameId,
        string gameTitle,
        string externalHint,
        IReadOnlyList<string> tags,
        DateTimeOffset? capturedAt,
        DateTimeOffset createdAt
    )
    {
        var id = Guid.NewGuid().ToString("N");
        var normalizedTags = NormalizeTags(tags);
        using var command = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {itemsTable}(
                account, id, category, title, creator, source_uri, game_id, game_title,
                external_hint, tags, captured_at, created_at
            )
            VALUES (
                {AccountParam}, $id, $category, $title, $creator, $sourceUri, $gameId, $gameTitle,
                $hint, $tags, {CapturedParam}, $created
            )
            """,
            ("$id", id),
            ("$category", string.IsNullOrWhiteSpace(category) ? GalleryScanner.DefaultCategory : category.Trim()),
            ("$title", title),
            ("$creator", creator),
            ("$sourceUri", sourceUri),
            ("$gameId", gameId),
            ("$gameTitle", gameTitle),
            ("$hint", externalHint),
            ("$tags", JsonSerializer.Serialize(normalizedTags)),
            (CapturedParam, FormatOptionalTimestamp(capturedAt)),
            ("$created", createdAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))
        );
        command.ExecuteNonQuery();
        return id;
    }

    private void FillBlankItemFields(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string itemId,
        string category,
        string creator,
        string sourceUri,
        string gameId,
        string gameTitle,
        string externalHint,
        IReadOnlyList<string> incomingTags,
        DateTimeOffset? capturedAt
    )
    {
        string[] mergedTags = [];
        if (incomingTags.Count > 0)
        {
            using var readTags = Command(
                connection,
                transaction,
                $"SELECT tags FROM {itemsTable} WHERE account = {AccountParam} AND id = {ItemIdParam}",
                (ItemIdParam, itemId)
            );
            var existingJson = readTags.ExecuteScalar() as string ?? "[]";
            var existingTags = JsonSerializer.Deserialize<string[]>(existingJson) ?? [];
            mergedTags = NormalizeTags(existingTags.Concat(incomingTags).ToArray());
        }

        using var command = Command(
            connection,
            transaction,
            $"""
            UPDATE {itemsTable}
            SET category = CASE WHEN category = '' OR category = 'Artwork' THEN CASE WHEN $category <> '' THEN $category ELSE category END ELSE category END,
                creator = CASE WHEN creator = '' THEN $creator ELSE creator END,
                source_uri = CASE WHEN source_uri = '' THEN $sourceUri ELSE source_uri END,
                game_id = CASE WHEN game_id = '' THEN $gameId ELSE game_id END,
                game_title = CASE WHEN game_title = '' THEN $gameTitle ELSE game_title END,
                external_hint = CASE WHEN external_hint = '' THEN $hint ELSE external_hint END,
                tags = CASE WHEN $hasTags = 1 THEN $tags ELSE tags END,
                captured_at = COALESCE(captured_at, {CapturedParam})
            WHERE account = {AccountParam} AND id = {ItemIdParam}
            """,
            ("$category", category),
            ("$creator", creator),
            ("$sourceUri", sourceUri),
            ("$gameId", gameId),
            ("$gameTitle", gameTitle),
            ("$hint", externalHint),
            ("$hasTags", incomingTags.Count > 0 ? 1 : 0),
            ("$tags", JsonSerializer.Serialize(mergedTags)),
            (CapturedParam, FormatOptionalTimestamp(capturedAt)),
            (ItemIdParam, itemId)
        );
        command.ExecuteNonQuery();
    }

    private int NextPageIndexForItem(SqliteConnection connection, SqliteTransaction transaction, string itemId)
    {
        using var command = Command(
            connection,
            transaction,
            $"SELECT COALESCE(MAX(page_index) + 1, 0) FROM {assetsTable} WHERE account = {AccountParam} AND item_id = {ItemIdParam}",
            (ItemIdParam, itemId)
        );
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private Dictionary<string, GalleryCachedFile> LoadKnownObservations(string scannerId, string fullRoot)
    {
        var map = new Dictionary<string, GalleryCachedFile>(StringComparer.Ordinal);
        using var connection = db.OpenScoped();
        using var command = Command(
            connection,
            null,
            $"""
            SELECT o.path, o.file_size, o.mtime_unix,
                   a.sha256, a.md5, a.width, a.height, a.aspect_bucket, a.format,
                   a.size_bytes, a.dominant_color, a.spatial_palette
            FROM {observationsTable} o
            JOIN {connectionsTable} c ON c.account = o.account AND c.id = o.connection_id
            JOIN {assetsTable} a ON a.account = o.account AND a.id = o.asset_id
            WHERE o.account = {AccountParam}
              AND c.local = 1
              AND c.provider = {ProviderParam}
              AND c.root_path = $root
              AND a.spatial_palette IS NOT NULL
              AND a.md5 <> ''
            """,
            (ProviderParam, scannerId),
            ("$root", fullRoot)
        );
        using var reader = command.ExecuteReader();
        var paletteOrdinal = reader.GetOrdinal("spatial_palette");
        while (reader.Read())
        {
            var palette = reader.IsDBNull(paletteOrdinal) ? null : (byte[])reader.GetValue(paletteOrdinal);
            if (palette is not { Length: SpatialColorPalette.BlobLength })
                continue;
            var path = reader.GetString(reader.GetOrdinal("path"));
            map[path] = new GalleryCachedFile(
                FileSize: reader.GetInt64(reader.GetOrdinal("file_size")),
                MtimeUnix: reader.GetInt64(reader.GetOrdinal("mtime_unix")),
                Image: new GalleryScannedImage(
                    Sha256: reader.GetString(reader.GetOrdinal("sha256")),
                    Md5: reader.GetString(reader.GetOrdinal("md5")),
                    Width: reader.GetInt32(reader.GetOrdinal("width")),
                    Height: reader.GetInt32(reader.GetOrdinal("height")),
                    AspectBucket: reader.GetString(reader.GetOrdinal("aspect_bucket")),
                    Format: reader.GetString(reader.GetOrdinal("format")),
                    SizeBytes: reader.GetInt64(reader.GetOrdinal("size_bytes")),
                    DominantColor: reader.GetString(reader.GetOrdinal("dominant_color")),
                    SpatialPalette: palette
                )
            );
        }
        return map;
    }

    private string InsertAsset(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string itemId,
        int pageIndex,
        GalleryScannedPage page
    )
    {
        var assetId = Guid.NewGuid().ToString("N");
        using var command = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {assetsTable}(
                account, id, item_id, page_index, sha256, md5, width, height, aspect_bucket,
                format, size_bytes, dominant_color, spatial_palette, caption, captured_at
            )
            VALUES (
                {AccountParam}, $id, {ItemIdParam}, $pageIndex, $sha, $md5, $width, $height, $aspect,
                $format, $size, $color, $palette, $caption, {CapturedParam}
            )
            """,
            ("$id", assetId),
            (ItemIdParam, itemId),
            ("$pageIndex", pageIndex),
            ("$sha", page.Image.Sha256),
            ("$md5", NormalizeHash(page.Image.Md5)),
            ("$width", page.Image.Width),
            ("$height", page.Image.Height),
            ("$aspect", page.Image.AspectBucket),
            ("$format", page.Image.Format),
            ("$size", page.Image.SizeBytes),
            ("$color", page.Image.DominantColor),
            ("$palette", page.Image.SpatialPalette),
            ("$caption", page.Caption),
            (CapturedParam, FormatOptionalTimestamp(page.CapturedAt))
        );
        command.ExecuteNonQuery();
        return assetId;
    }

    private void UpdateAssetMetadataIfNeeded(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string assetId,
        GalleryScannedPage page
    )
    {
        using var command = Command(
            connection,
            transaction,
            $"""
            UPDATE {assetsTable}
            SET md5 = CASE WHEN md5 = '' THEN $md5 ELSE md5 END,
                caption = CASE WHEN caption = '' AND $caption <> '' THEN $caption ELSE caption END,
                captured_at = COALESCE(captured_at, {CapturedParam}),
                spatial_palette = COALESCE(spatial_palette, $palette),
                dominant_color = CASE WHEN dominant_color = '#2E3440' THEN $color ELSE dominant_color END
            WHERE account = {AccountParam} AND id = $assetId
            """,
            ("$md5", NormalizeHash(page.Image.Md5)),
            ("$caption", page.Caption),
            (CapturedParam, FormatOptionalTimestamp(page.CapturedAt)),
            ("$palette", page.Image.SpatialPalette),
            ("$color", page.Image.DominantColor),
            ("$assetId", assetId)
        );
        command.ExecuteNonQuery();
    }

    private void UpsertLocalObservation(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string connectionId,
        string itemId,
        string assetId,
        string deviceName,
        GalleryScannedPage page
    )
    {
        var mtimeUnix = new DateTimeOffset(page.File.LastWriteTimeUtc).ToUnixTimeSeconds();
        using var command = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {observationsTable}(
                account, connection_id, evidence_key, item_id, asset_id, provider, external_id,
                content_md5, device, path, file_size, mtime_unix, status, present
            )
            VALUES (
                {AccountParam}, {ConnectionIdParam}, $path, {ItemIdParam}, $assetId, {ProviderParam}, {ExternalIdParam},
                $md5, $device, $path, $fileSize, $mtime, 'local', 1
            )
            ON CONFLICT(account, connection_id, evidence_key) DO UPDATE SET
                item_id = excluded.item_id,
                asset_id = excluded.asset_id,
                provider = excluded.provider,
                external_id = excluded.external_id,
                content_md5 = excluded.content_md5,
                device = excluded.device,
                file_size = excluded.file_size,
                mtime_unix = excluded.mtime_unix,
                present = 1
            """,
            (ConnectionIdParam, connectionId),
            ("$path", page.File.FullName),
            (ItemIdParam, itemId),
            ("$assetId", assetId),
            (ProviderParam, page.Provider),
            (ExternalIdParam, page.ExternalId),
            ("$md5", NormalizeHash(page.Image.Md5)),
            ("$device", deviceName),
            ("$fileSize", page.File.Length),
            ("$mtime", mtimeUnix)
        );
        command.ExecuteNonQuery();
    }

    private void UpsertOnlineObservation(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ConnectionRow connRow,
        string itemId,
        PlatformGalleryItem remote,
        string normalizedMd5
    )
    {
        var evidenceKey = $"{connRow.Provider}:{remote.ExternalId}";
        using var command = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {observationsTable}(
                account, connection_id, evidence_key, item_id, asset_id, provider, external_id,
                content_md5, device, path, file_size, mtime_unix, status, present
            )
            VALUES (
                {AccountParam}, {ConnectionIdParam}, $evidence, {ItemIdParam}, '', {ProviderParam}, {ExternalIdParam},
                $md5, '', $sourceUri, 0, 0, $status, 1
            )
            ON CONFLICT(account, connection_id, evidence_key) DO UPDATE SET
                item_id = excluded.item_id,
                provider = excluded.provider,
                external_id = excluded.external_id,
                content_md5 = CASE WHEN excluded.content_md5 <> '' THEN excluded.content_md5 ELSE content_md5 END,
                path = excluded.path,
                status = excluded.status,
                present = 1
            """,
            (ConnectionIdParam, connRow.Id),
            ("$evidence", evidenceKey),
            (ItemIdParam, itemId),
            (ProviderParam, connRow.Provider),
            (ExternalIdParam, remote.ExternalId),
            ("$md5", normalizedMd5),
            ("$sourceUri", remote.SourceUri ?? string.Empty),
            ("$status", string.IsNullOrWhiteSpace(remote.Status) ? "Saved" : remote.Status)
        );
        command.ExecuteNonQuery();
    }

    private int CountPresentObservations(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string connectionId
    )
    {
        using var command = Command(
            connection,
            transaction,
            $"SELECT COUNT(*) FROM {observationsTable} WHERE account = {AccountParam} AND connection_id = {ConnectionIdParam} AND present = 1",
            (ConnectionIdParam, connectionId)
        );
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static string FormatExternalHint(string provider, string externalId) =>
        !string.IsNullOrWhiteSpace(provider) && !string.IsNullOrWhiteSpace(externalId)
            ? $"{provider}:{externalId}"
            : string.Empty;

    private static string NormalizeHash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();

    private sealed record ExistingAssetRef(string AssetId, string ItemId);

    private sealed record ConnectionRow(
        string Id,
        string Provider,
        string ExternalId,
        bool Local,
        string RootPath,
        string Label,
        string Credential
    );
}
