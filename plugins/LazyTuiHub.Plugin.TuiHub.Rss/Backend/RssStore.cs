using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssStore(PluginSqliteDatabase db, IPluginAccess access)
{
    internal const string CollectionName = "feeds";
    private const int SearchScanLimit = 500;
    private const string AccountParameter = "$account";
    private const string FeedParameter = "$feed";
    private const string FeedTitleColumn = "feed_title";

    public FeedRecord Subscribe(SubscribeFeed request, bool reuseUrl = false) =>
        db.Transaction(access, CollectionName, AccessMode.Read | AccessMode.Write, (connection, transaction) =>
        {
            var account = access.CurrentSpace;
            var displayName = request.DisplayName;
            var existing = ReadRequest(connection, transaction, account, request.RequestId);
            if (existing is not null)
            {
                if (
                    !existing.Url.Equals(request.Url.AbsoluteUri, StringComparison.Ordinal)
                    || !existing.DisplayName.Equals(displayName, StringComparison.Ordinal)
                    || (!string.IsNullOrEmpty(request.Id) && !existing.Id.Equals(request.Id, StringComparison.Ordinal))
                )
                    throw new RssConflictException(
                        "REQUEST_ID_REUSED",
                        "The request ID was already used for a different subscription."
                    );
                return existing;
            }
            var feed = new FeedRecord(
                string.IsNullOrEmpty(request.Id) ? Guid.NewGuid().ToString("D") : request.Id,
                request.Url.AbsoluteUri,
                displayName,
                account
            );
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO feeds(id, account_id, url, display_name, request_id) VALUES ($id, $account, $url, $title, $request)
                ON CONFLICT DO NOTHING
                """;
            command.AddValue("$id", feed.Id);
            command.AddValue(AccountParameter, account);
            command.AddValue("$url", feed.Url);
            command.AddValue("$title", feed.DisplayName);
            command.AddValue("$request", string.IsNullOrEmpty(request.RequestId) ? null : request.RequestId);
            if (command.ExecuteNonQuery() == 0)
            {
                if (reuseUrl && FindByUrl(connection, transaction, account, feed.Url) is { } saved)
                    return saved;
                throw new RssConflictException("FEED_EXISTS", "A subscription with that ID or URL already exists.");
            }
            return feed;
        });

    public FeedRecord Rename(string id, string title)
    {
        var account = access.CurrentSpace;
        using var connection = db.Open(access, CollectionName, AccessMode.Read | AccessMode.Write, id);
        using var command = connection.CreateCommand();
        command.CommandText =
            "UPDATE feeds SET display_name=$title WHERE account_id=$account AND id=$feed RETURNING url,display_name,feed_title";
        command.AddValue(AccountParameter, account);
        command.AddValue(FeedParameter, id);
        command.AddValue("$title", title);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new(id, reader.GetString(0), reader.GetString(1), account)
            {
                FeedTitle = reader.GetString(reader.GetOrdinal(FeedTitleColumn)),
            }
            : throw new KeyNotFoundException("The subscription does not exist.");
    }

    public void Delete(string id)
    {
        var account = access.CurrentSpace;
        using var connection = db.Open(access, CollectionName, AccessMode.Read | AccessMode.Write, id);
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM feeds WHERE account_id=$account AND id=$feed";
        command.AddValue(AccountParameter, account);
        command.AddValue(FeedParameter, id);
        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException("The subscription does not exist.");
    }

    public void CaptureTitle(string id, string title)
    {
        if (string.IsNullOrWhiteSpace(title) || !access.Allows(CollectionName, AccessMode.Write, id))
            return;
        using var connection = db.OpenScoped(access);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE feeds SET feed_title=$title WHERE account_id=$account AND id=$feed";
        command.AddValue("$title", title.Trim());
        command.AddValue(AccountParameter, access.CurrentSpace);
        command.AddValue(FeedParameter, id);
        command.ExecuteNonQuery();
    }

    public IEnumerable<FeedRecord> ReadFeeds(FeedSelection selection)
    {
        var account = access.CurrentSpace;
        using var connection = db.OpenScoped(access);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, url, display_name, feed_title FROM feeds
            WHERE account_id = $account AND ($feed IS NULL OR id = $feed) AND id > $after
                AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
                AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY id LIMIT $count
            """;
        command.AddValue(AccountParameter, account);
        command.AddValue("$allowed", access.ReadableChildrenJson(CollectionName));
        command.AddValue("$excluded", access.ExcludedChildrenJson(CollectionName));
        command.AddValue(FeedParameter, selection.FeedId);
        command.AddValue("$after", selection.AfterId);
        command.AddValue("$count", selection.Count);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            yield return new(
                reader.GetString(reader.GetOrdinal("id")),
                reader.GetString(reader.GetOrdinal("url")),
                reader.GetString(reader.GetOrdinal("display_name")),
                account
            )
            {
                FeedTitle = reader.GetString(reader.GetOrdinal(FeedTitleColumn)),
            };
    }

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string query, int limit)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0 || limit <= 0 || access.ReadableChildren(CollectionName) is { Length: 0 })
            return [];
        return ReadFeeds(new(Count: SearchScanLimit))
            .Where(feed =>
                feed.DisplayName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || feed.FeedTitle.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || feed.Url.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            )
            .Take(limit)
            .Select(feed =>
            {
                var label = ResolveFeedLabel(feed);
                return new PluginSearchHit("feed", label, access.ResourceUriFor(CollectionName, feed.Id), feed.Url);
            })
            .ToArray();
    }

    private static string ResolveFeedLabel(FeedRecord feed)
    {
        if (!string.IsNullOrWhiteSpace(feed.DisplayName))
            return feed.DisplayName;
        if (!string.IsNullOrWhiteSpace(feed.FeedTitle))
            return feed.FeedTitle;
        return feed.Url;
    }

    private FeedRecord? FindByUrl(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string account,
        string url
    )
    {
        using var find = connection.CreateCommand();
        find.Transaction = transaction;
        find.CommandText = "SELECT id,display_name,feed_title FROM feeds WHERE account_id=$account AND url=$url";
        find.AddValue(AccountParameter, account);
        find.AddValue("$url", url);
        using var row = find.ExecuteReader();
        if (!row.Read())
            return null;
        var id = row.GetString(0);
        access.Require(CollectionName, AccessMode.Read, id);
        return new FeedRecord(id, url, row.GetString(1), account)
        {
            FeedTitle = row.GetString(row.GetOrdinal(FeedTitleColumn)),
        };
    }

    private static FeedRecord? ReadRequest(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string account,
        string requestId
    )
    {
        if (string.IsNullOrEmpty(requestId))
            return null;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "SELECT id, url, display_name, feed_title FROM feeds WHERE account_id = $account AND request_id = $request";
        command.AddValue("$request", requestId);
        command.AddValue(AccountParameter, account);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new(
                reader.GetString(reader.GetOrdinal("id")),
                reader.GetString(reader.GetOrdinal("url")),
                reader.GetString(reader.GetOrdinal("display_name")),
                account
            )
            {
                FeedTitle = reader.GetString(reader.GetOrdinal(FeedTitleColumn)),
            }
            : null;
    }
}
