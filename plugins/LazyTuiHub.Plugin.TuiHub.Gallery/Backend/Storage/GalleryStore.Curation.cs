using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Framework;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed partial class GalleryStore
{
    private const int MinRating = 0;
    private const int MaxRating = 5;
    private const string ItemNotFoundMessage = "Gallery item not found.";

    public GalleryItemRecord EditItem(
        string itemId,
        string? title = null,
        string? category = null,
        string? creator = null,
        string? sourceUri = null,
        bool updateGameLink = false,
        string? gameId = null,
        string? gameTitle = null,
        bool updateTags = false,
        IReadOnlyList<string>? tags = null,
        bool updateFavorite = false,
        bool favorite = false,
        bool updateRating = false,
        int rating = 0,
        bool updateNotes = false,
        string? notes = null
    )
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, itemId);
        ValidateOptionalRating(updateRating, rating);

        var updated = db.TransactionScoped(
            (connection, transaction) =>
            {
                var current = LoadSingleItem(connection, transaction, itemId)
                    ?? throw new KeyNotFoundException(ItemNotFoundMessage);
                var fields = new ItemEditFields(
                    Title: string.IsNullOrWhiteSpace(title) ? current.Title : title.Trim(),
                    Category: string.IsNullOrWhiteSpace(category) ? current.Category : category.Trim(),
                    Creator: creator is null ? current.Creator : creator.Trim(),
                    SourceUri: sourceUri is null ? current.SourceUri : sourceUri.Trim(),
                    GameId: updateGameLink ? (gameId ?? string.Empty).Trim() : current.GameId,
                    GameTitle: updateGameLink ? (gameTitle ?? string.Empty).Trim() : current.GameTitle,
                    Tags: updateTags ? NormalizeTags(tags) : current.Tags,
                    Favorite: updateFavorite ? favorite : current.Favorite,
                    Rating: updateRating ? rating : current.Rating,
                    Notes: updateNotes ? (notes ?? string.Empty).Trim() : current.Notes
                );
                UpdateItemMetadataRow(connection, transaction, itemId, fields);
                PersistFieldOverrides(
                    connection,
                    transaction,
                    itemId,
                    title,
                    category,
                    creator,
                    sourceUri,
                    updateGameLink,
                    fields,
                    updateTags,
                    updateNotes
                );
                return LoadSingleItem(connection, transaction, itemId)!;
            }
        );

        NotifyChanged("edit");
        return updated;
    }

    public GalleryImportedEntry ImportCatalogEntry(GalleryCatalogMetadata metadata, string? targetItemId)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        if (!string.IsNullOrWhiteSpace(targetItemId))
            db.Require(Collection, AccessMode.Read | AccessMode.Write, targetItemId);
        else
            db.Require(Collection, AccessMode.Read | AccessMode.Write);

        var now = DateTimeOffset.UtcNow;
        var resolved = db.TransactionScoped(
            (connection, transaction) =>
            {
                var itemId = targetItemId;
                if (string.IsNullOrWhiteSpace(itemId))
                {
                    itemId = LookupItemByExternalKey(connection, transaction, metadata.ProviderId, metadata.ExternalId)
                        ?? (
                            !string.IsNullOrWhiteSpace(metadata.ContentMd5)
                                ? LookupItemByMd5(connection, transaction, NormalizeHash(metadata.ContentMd5))
                                : null
                        );
                    if (itemId is null)
                    {
                        itemId = InsertItem(
                            connection,
                            transaction,
                            metadata.Category ?? GalleryScanner.DefaultCategory,
                            string.IsNullOrWhiteSpace(metadata.Title)
                                ? $"{metadata.ProviderId} #{metadata.ExternalId}"
                                : metadata.Title,
                            metadata.Creator ?? string.Empty,
                            metadata.SourceUri,
                            gameId: string.Empty,
                            gameTitle: string.Empty,
                            externalHint: FormatExternalHint(metadata.ProviderId, metadata.ExternalId),
                            tags: metadata.Tags ?? [],
                            capturedAt: metadata.CapturedAt,
                            createdAt: now
                        );
                    }
                }
                else if (LoadSingleItem(connection, transaction, itemId) is null)
                {
                    throw new KeyNotFoundException(ItemNotFoundMessage);
                }

                UpsertCatalogSource(connection, transaction, itemId, metadata, now);
                return LoadSingleItem(connection, transaction, itemId)!;
            }
        );

        NotifyChanged("import_catalog");
        return new GalleryImportedEntry(resolved.Id, resolved.Title);
    }

    public async Task<GalleryCatalogMetadata[]> SearchCatalogAsync(
        string providerId,
        string query,
        CancellationToken token
    )
    {
        db.Require(Collection, AccessMode.Read);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        var catalog = ResolveCatalog(providerId);
        if (workflows is not null)
            return await new GalleryProviderOperations(catalog.ProviderId, workflows).SearchAsync(query.Trim(), token);
        return await catalog.SearchAsync(query.Trim(), token);
    }

    public async Task<GalleryItemRecord> LinkCatalogAsync(
        string itemId,
        string providerId,
        string externalId,
        CancellationToken token
    )
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);

        var catalog = ResolveCatalog(providerId);
        if (workflows is not null)
        {
            await new GalleryProviderOperations(catalog.ProviderId, workflows).ImportAsync(
                externalId.Trim(),
                token,
                itemId
            );
        }
        else
        {
            var metadata = await catalog.LookupAsync(externalId.Trim(), token);
            ImportCatalogEntry(metadata, itemId);
        }
        return InspectItem(itemId);
    }

    public GalleryItemRecord UnlinkCatalog(string itemId, string providerId)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);

        var updated = db.TransactionScoped(
            (connection, transaction) =>
            {
                using var cmd = Command(
                    connection,
                    transaction,
                    $"DELETE FROM {sourcesTable} WHERE account = {AccountParam} AND item_id = {ItemIdParam} AND provider = {ProviderParam}",
                    (ItemIdParam, itemId),
                    (ProviderParam, providerId.Trim())
                );
                cmd.ExecuteNonQuery();
                return LoadSingleItem(connection, transaction, itemId)
                    ?? throw new KeyNotFoundException(ItemNotFoundMessage);
            }
        );

        NotifyChanged("unlink_catalog");
        return updated;
    }

    public async Task<(GalleryItemRecord Item, int LinkedCount)> FillItemAsync(string itemId, CancellationToken token)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, itemId);
        var current = InspectItem(itemId);
        var linkedProviders = new HashSet<string>(
            (current.CatalogLinks ?? []).Select(link => link.Provider),
            StringComparer.OrdinalIgnoreCase
        );
        var availableCatalogs = registeredCatalogs
            .Where(c => c.IsAvailable)
            .ToDictionary(c => c.ProviderId, StringComparer.OrdinalIgnoreCase);

        var linkedCount = 0;

        // 1. Direct provider/externalId anchors observed by probes or online accounts.
        var directAnchors = current
            .Pages.SelectMany(p => p.Observations)
            .Select(obs => (obs.Provider, obs.ExternalId))
            .Concat((current.AccountObservations ?? []).Select(obs => (obs.Provider, obs.ExternalId)))
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Provider) && !string.IsNullOrWhiteSpace(pair.ExternalId))
            .GroupBy(pair => pair.Provider, StringComparer.OrdinalIgnoreCase);

        foreach (var group in directAnchors)
        {
            if (linkedProviders.Contains(group.Key) || !availableCatalogs.TryGetValue(group.Key, out var catalog))
                continue;
            var ids = group.Select(pair => pair.ExternalId).Distinct(StringComparer.Ordinal).ToArray();
            if (ids.Length != 1)
                continue;
            await LinkCatalogAsync(itemId, catalog.ProviderId, ids[0], token);
            linkedProviders.Add(catalog.ProviderId);
            linkedCount++;
        }

        // 2. Content MD5 lookup across hash-capable catalogs (for example Danbooru md5:<hash>).
        var md5Hashes = current
            .Pages.Select(p => p.Md5)
            .Where(hash => !string.IsNullOrWhiteSpace(hash))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (md5Hashes.Length > 0)
        {
            foreach (var catalog in availableCatalogs.Values.Where(c => c.SupportsHashLookup))
            {
                if (linkedProviders.Contains(catalog.ProviderId))
                    continue;
                var matchedId = await FindUniqueHashMatchAsync(catalog, md5Hashes, token);
                if (matchedId is null)
                    continue;
                await LinkCatalogAsync(itemId, catalog.ProviderId, matchedId, token);
                linkedProviders.Add(catalog.ProviderId);
                linkedCount++;
            }
        }

        return (InspectItem(itemId), linkedCount);
    }

    public GalleryItemRecord GroupItems(IReadOnlyList<string> itemIds, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(itemIds);
        var distinctIds = itemIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (distinctIds.Length < 2)
            throw new ArgumentException(
                "At least two distinct gallery items are required to form a set.",
                nameof(itemIds)
            );

        foreach (var id in distinctIds)
            db.Require(Collection, AccessMode.Read | AccessMode.Write, id);

        var merged = db.TransactionScoped(
            (connection, transaction) =>
            {
                var loaded = distinctIds
                    .Select(id =>
                        LoadSingleItem(connection, transaction, id)
                        ?? throw new KeyNotFoundException($"Gallery item '{id}' does not exist.")
                    )
                    .ToArray();

                var primary = loaded[0];
                ReindexAssetsIntoItem(
                    connection,
                    transaction,
                    primary.Id,
                    loaded.SelectMany(item => item.Pages).ToArray()
                );
                var mergedFields = MergeGroupFields(loaded, title);
                UpdateItemMetadataRow(connection, transaction, primary.Id, mergedFields);
                if (!string.IsNullOrWhiteSpace(title))
                    UpsertOverride(
                        connection,
                        transaction,
                        primary.Id,
                        "title",
                        JsonSerializer.Serialize(mergedFields.Title)
                    );
                AbsorbChildItems(connection, transaction, primary.Id, loaded.Skip(1));
                return LoadSingleItem(connection, transaction, primary.Id)!;
            }
        );

        NotifyChanged("group");
        return merged;
    }

    public IReadOnlyList<GalleryItemRecord> SplitItem(string itemId)
    {
        db.Require(Collection, AccessMode.Read | AccessMode.Write, itemId);
        db.Require(Collection, AccessMode.Read | AccessMode.Write);

        var splitItems = db.TransactionScoped(
            (connection, transaction) =>
            {
                var source = LoadSingleItem(connection, transaction, itemId)
                    ?? throw new KeyNotFoundException(ItemNotFoundMessage);
                if (source.Pages.Count < 2)
                    throw new InvalidOperationException("Only multi-page items with at least two pages can be split.");

                var resultIds = new List<string>(source.Pages.Count) { source.Id };
                var createdIso = source.CreatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
                var tagsJson = JsonSerializer.Serialize(source.Tags);

                MoveAssetToItem(connection, transaction, source.Pages[0].Id, source.Id, 0);
                for (var index = 1; index < source.Pages.Count; index++)
                {
                    var page = source.Pages[index];
                    var newId = InsertSplitPageItem(connection, transaction, source, page, index, tagsJson, createdIso);
                    MoveAssetToItem(connection, transaction, page.Id, newId, 0);
                    resultIds.Add(newId);
                }

                return resultIds.Select(id => LoadSingleItem(connection, transaction, id)!).ToArray();
            }
        );

        NotifyChanged("split");
        return splitItems;
    }

    private IGalleryCatalog ResolveCatalog(string providerId)
    {
        var catalog = registeredCatalogs.FirstOrDefault(c =>
            string.Equals(c.ProviderId, providerId.Trim(), StringComparison.OrdinalIgnoreCase)
        );
        if (catalog is null)
            throw new InvalidOperationException($"Gallery catalog provider '{providerId}' is not active.");
        if (!catalog.IsAvailable)
            throw new InvalidOperationException(catalog.StatusDetail);
        return catalog;
    }

    private async Task<string?> FindUniqueHashMatchAsync(
        IGalleryCatalog catalog,
        string[] md5Hashes,
        CancellationToken token
    )
    {
        var foundIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var md5 in md5Hashes)
        {
            var hits = await SearchCatalogAsync(catalog.ProviderId, "md5:" + md5, token);
            foreach (var hitId in hits.Select(hit => hit.ExternalId).Where(id => !string.IsNullOrWhiteSpace(id)))
                foundIds.Add(hitId);
            if (foundIds.Count > 1)
                return null;
        }
        return foundIds.Count == 1 ? foundIds.Single() : null;
    }

    private void UpsertCatalogSource(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string itemId,
        GalleryCatalogMetadata metadata,
        DateTimeOffset importedAt
    )
    {
        using var command = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {sourcesTable}(account, item_id, provider, external_id, metadata_json, imported_at)
            VALUES ({AccountParam}, {ItemIdParam}, {ProviderParam}, {ExternalIdParam}, $json, $imported)
            ON CONFLICT(account, item_id, provider) DO UPDATE SET
                external_id = excluded.external_id,
                metadata_json = excluded.metadata_json,
                imported_at = excluded.imported_at
            """,
            (ItemIdParam, itemId),
            (ProviderParam, metadata.ProviderId),
            (ExternalIdParam, metadata.ExternalId),
            ("$json", JsonSerializer.Serialize(metadata)),
            ("$imported", importedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))
        );
        command.ExecuteNonQuery();
    }

    private void PersistFieldOverrides(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string itemId,
        string? title,
        string? category,
        string? creator,
        string? sourceUri,
        bool updateGameLink,
        ItemEditFields fields,
        bool updateTags,
        bool updateNotes
    )
    {
        if (!string.IsNullOrWhiteSpace(title))
            UpsertOverride(connection, transaction, itemId, "title", JsonSerializer.Serialize(fields.Title));
        if (!string.IsNullOrWhiteSpace(category))
            UpsertOverride(connection, transaction, itemId, "category", JsonSerializer.Serialize(fields.Category));
        if (creator is not null)
            UpsertOverride(connection, transaction, itemId, "creator", JsonSerializer.Serialize(fields.Creator));
        if (sourceUri is not null)
            UpsertOverride(connection, transaction, itemId, "source_uri", JsonSerializer.Serialize(fields.SourceUri));
        if (updateGameLink)
            UpsertOverride(
                connection,
                transaction,
                itemId,
                "game",
                JsonSerializer.Serialize(new GameLinkOverride(fields.GameId, fields.GameTitle))
            );
        if (updateTags)
            UpsertOverride(connection, transaction, itemId, "tags", JsonSerializer.Serialize(fields.Tags));
        if (updateNotes)
            UpsertOverride(connection, transaction, itemId, "notes", JsonSerializer.Serialize(fields.Notes));
    }

    private void UpsertOverride(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string itemId,
        string field,
        string valueJson
    )
    {
        using var command = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {overridesTable}(account, item_id, field, value_json)
            VALUES ({AccountParam}, {ItemIdParam}, $field, $value)
            ON CONFLICT(account, item_id, field) DO UPDATE SET value_json = excluded.value_json
            """,
            (ItemIdParam, itemId),
            ("$field", field),
            ("$value", valueJson)
        );
        command.ExecuteNonQuery();
    }

    private void UpdateItemMetadataRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string itemId,
        ItemEditFields fields
    )
    {
        using var command = Command(
            connection,
            transaction,
            $"""
            UPDATE {itemsTable}
            SET title = $title,
                category = $category,
                creator = $creator,
                source_uri = $sourceUri,
                game_id = $gameId,
                game_title = $gameTitle,
                tags = $tags,
                favorite = $favorite,
                rating = $rating,
                notes = $notes
            WHERE account = {AccountParam} AND id = {ItemIdParam}
            """,
            ("$title", fields.Title),
            ("$category", fields.Category),
            ("$creator", fields.Creator),
            ("$sourceUri", fields.SourceUri),
            ("$gameId", fields.GameId),
            ("$gameTitle", fields.GameTitle),
            ("$tags", JsonSerializer.Serialize(fields.Tags)),
            ("$favorite", fields.Favorite ? 1 : 0),
            ("$rating", fields.Rating),
            ("$notes", fields.Notes),
            (ItemIdParam, itemId)
        );
        command.ExecuteNonQuery();
    }

    private void ReindexAssetsIntoItem(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string targetItemId,
        GalleryAssetRecord[] orderedAssets
    )
    {
        for (var index = 0; index < orderedAssets.Length; index++)
            MoveAssetToItem(connection, transaction, orderedAssets[index].Id, targetItemId, index);
    }

    private void MoveAssetToItem(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string assetId,
        string targetItemId,
        int pageIndex
    )
    {
        using (
            var updateAsset = Command(
                connection,
                transaction,
                $"UPDATE {assetsTable} SET item_id = {ItemIdParam}, page_index = $pageIndex WHERE account = {AccountParam} AND id = $assetId",
                (ItemIdParam, targetItemId),
                ("$pageIndex", pageIndex),
                ("$assetId", assetId)
            )
        )
            updateAsset.ExecuteNonQuery();

        using var updateObs = Command(
            connection,
            transaction,
            $"UPDATE {observationsTable} SET item_id = {ItemIdParam} WHERE account = {AccountParam} AND asset_id = $assetId",
            (ItemIdParam, targetItemId),
            ("$assetId", assetId)
        );
        updateObs.ExecuteNonQuery();
    }

    private void AbsorbChildItems(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string primaryItemId,
        IEnumerable<GalleryItemRecord> items
    )
    {
        foreach (var absorbedId in items.Select(absorbed => absorbed.Id))
        {
            using (
                var moveObs = Command(
                    connection,
                    transaction,
                    $"UPDATE {observationsTable} SET item_id = $primaryId WHERE account = {AccountParam} AND item_id = {ItemIdParam}",
                    ("$primaryId", primaryItemId),
                    (ItemIdParam, absorbedId)
                )
            )
                moveObs.ExecuteNonQuery();

            using (
                var moveSources = Command(
                    connection,
                    transaction,
                    $"UPDATE OR IGNORE {sourcesTable} SET item_id = $primaryId WHERE account = {AccountParam} AND item_id = {ItemIdParam}",
                    ("$primaryId", primaryItemId),
                    (ItemIdParam, absorbedId)
                )
            )
                moveSources.ExecuteNonQuery();

            using (
                var deleteSources = Command(
                    connection,
                    transaction,
                    $"DELETE FROM {sourcesTable} WHERE account = {AccountParam} AND item_id = {ItemIdParam}",
                    (ItemIdParam, absorbedId)
                )
            )
                deleteSources.ExecuteNonQuery();

            using (
                var deleteOverrides = Command(
                    connection,
                    transaction,
                    $"DELETE FROM {overridesTable} WHERE account = {AccountParam} AND item_id = {ItemIdParam}",
                    (ItemIdParam, absorbedId)
                )
            )
                deleteOverrides.ExecuteNonQuery();

            using var deleteItem = Command(
                connection,
                transaction,
                $"DELETE FROM {itemsTable} WHERE account = {AccountParam} AND id = {ItemIdParam}",
                (ItemIdParam, absorbedId)
            );
            deleteItem.ExecuteNonQuery();
        }
    }

    private string InsertSplitPageItem(
        SqliteConnection connection,
        SqliteTransaction transaction,
        GalleryItemRecord source,
        GalleryAssetRecord page,
        int index,
        string tagsJson,
        string createdIso
    )
    {
        var newId = Guid.NewGuid().ToString("N");
        var pageTitle = !string.IsNullOrWhiteSpace(page.Caption)
            ? page.Caption
            : string.Create(CultureInfo.InvariantCulture, $"{source.Title} ({index + 1})");

        using var insertItem = Command(
            connection,
            transaction,
            $"""
            INSERT INTO {itemsTable}(
                account, id, category, title, creator, source_uri, game_id, game_title,
                external_hint, tags, favorite, rating, notes, captured_at, created_at
            )
            VALUES (
                {AccountParam}, $id, $category, $title, $creator, $sourceUri, $gameId, $gameTitle,
                $hint, $tags, $favorite, $rating, $notes, {CapturedParam}, $created
            )
            """,
            ("$id", newId),
            ("$category", source.Category),
            ("$title", pageTitle),
            ("$creator", source.Creator),
            ("$sourceUri", source.SourceUri),
            ("$gameId", source.GameId),
            ("$gameTitle", source.GameTitle),
            ("$hint", source.ExternalHint),
            ("$tags", tagsJson),
            ("$favorite", source.Favorite ? 1 : 0),
            ("$rating", source.Rating),
            ("$notes", source.Notes),
            (CapturedParam, FormatOptionalTimestamp(page.CapturedAt ?? source.CapturedAt)),
            ("$created", createdIso)
        );
        insertItem.ExecuteNonQuery();
        return newId;
    }

    private static ItemEditFields MergeGroupFields(GalleryItemRecord[] loaded, string? title)
    {
        var primary = loaded[0];
        return new ItemEditFields(
            Title: string.IsNullOrWhiteSpace(title) ? primary.Title : title.Trim(),
            Category: primary.Category,
            Creator: FirstNonEmpty(loaded.Select(i => i.Creator)),
            SourceUri: FirstNonEmpty(loaded.Select(i => i.SourceUri)),
            GameId: FirstNonEmpty(loaded.Select(i => i.GameId)),
            GameTitle: FirstNonEmpty(loaded.Select(i => i.GameTitle)),
            Tags: NormalizeTags(loaded.SelectMany(i => i.Tags).ToArray()),
            Favorite: loaded.Any(i => i.Favorite),
            Rating: loaded.Max(i => i.Rating),
            Notes: string.Join("\n", loaded.Select(i => i.Notes).Where(n => !string.IsNullOrWhiteSpace(n)))
        );
    }

    private static void ValidateOptionalRating(bool updateRating, int rating)
    {
        if (updateRating && (rating < MinRating || rating > MaxRating))
            throw new ArgumentOutOfRangeException(nameof(rating), "Rating must be between 0 and 5.");
    }

    private static string[] NormalizeTags(IReadOnlyList<string>? tags) =>
        (tags ?? [])
            .Select(tag => tag.Trim())
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string FirstNonEmpty(IEnumerable<string> values) =>
        values.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? string.Empty;

    private sealed record ItemEditFields(
        string Title,
        string Category,
        string Creator,
        string SourceUri,
        string GameId,
        string GameTitle,
        string[] Tags,
        bool Favorite,
        int Rating,
        string Notes
    );
}
