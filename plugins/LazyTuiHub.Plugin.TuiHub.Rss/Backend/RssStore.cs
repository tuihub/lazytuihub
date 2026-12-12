using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "All interpolated table/index identifiers come from hexadecimal DaoNames; record values use parameters."
)]
[SuppressMessage(
    "Major Code Smell",
    "S2077:Formatting SQL queries is security-sensitive",
    Justification = "Interpolated identifiers are generated from fixed prefixes and hexadecimal encoding."
)]
internal sealed class RssStore
{
    private const string CollectionName = "feeds";
    private const string AccountParameter = "$account";
    private const string FeedParameter = "$feed";
    private const string FeedTitleColumn = "feed_title";
    private readonly IConnectionSource database;
    private readonly BusinessStorage submissions;
    private readonly ResourceAccess access;
    private string Collection => ResourceUri.InAccount(PluginProject.Id, access.Account, CollectionName);
    private readonly string feeds;

    public RssStore(DaoScope daos, BusinessStorage submissions, ResourceAccess access)
    {
        database = daos.Get<IConnectionSource>("database");
        this.submissions = submissions;
        this.access = access;
        feeds = DaoNames.Table(daos.Table(CollectionName));
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE TABLE IF NOT EXISTS {feeds} (
                id TEXT NOT NULL,
                account_id TEXT NOT NULL,
                url TEXT NOT NULL,
                display_name TEXT NOT NULL,
                feed_title TEXT NOT NULL DEFAULT '',
                request_id TEXT,
                PRIMARY KEY(account_id, id),
                UNIQUE(account_id, url),
                UNIQUE(account_id, request_id)
            );
            """;
        command.ExecuteNonQuery();
    }

    public FeedRecord Subscribe(SubscribeFeed request, bool reuseUrl = false) =>
        submissions.Write(database, (connection, transaction) =>
        {
            access.Require(Collection, AccessMode.Read | AccessMode.Write);
            var account = access.Account;
            var displayName = request.DisplayName;
            var existing = ReadRequest(connection, transaction, request.RequestId);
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
                return new BusinessChange<FeedRecord>(existing, [existing.Reference], []);
            }
            var feed = new FeedRecord(
                string.IsNullOrEmpty(request.Id) ? Guid.NewGuid().ToString("D") : request.Id,
                request.Url.AbsoluteUri,
                displayName,
                account
            );
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"""
                INSERT INTO {feeds}(id, account_id, url, display_name, request_id) VALUES ($id, $account, $url, $title, $request)
                ON CONFLICT DO NOTHING
                """;
            command.AddValue("$id", feed.Id);
            command.AddValue(AccountParameter, account);
            command.AddValue("$url", feed.Url);
            command.AddValue("$title", feed.DisplayName);
            command.AddValue("$request", string.IsNullOrEmpty(request.RequestId) ? DBNull.Value : request.RequestId);
            if (command.ExecuteNonQuery() == 0)
            {
                if (reuseUrl && FindByUrl(connection, transaction, feed.Url) is { } saved)
                    return new BusinessChange<FeedRecord>(saved, [], []);
                throw new RssConflictException("FEED_EXISTS", "A subscription with that ID or URL already exists.");
            }
            return new BusinessChange<FeedRecord>(feed, [feed.Reference], []);
        });

    public FeedRecord Rename(string id, string title)
    {
        var account = access.Account;
        access.Require(
            ResourceUri.InAccount(PluginProject.Id, account, CollectionName, id),
            AccessMode.Read | AccessMode.Write
        );
        using var db = database.Open();
        using var command = db.CreateCommand();
        command.CommandText =
            $"UPDATE {feeds} SET display_name=$title WHERE account_id=$account AND id=$feed RETURNING url,display_name,feed_title";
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
        var account = access.Account;
        access.Require(
            ResourceUri.InAccount(PluginProject.Id, account, CollectionName, id),
            AccessMode.Read | AccessMode.Write
        );
        using var db = database.Open();
        using var command = db.CreateCommand();
        command.CommandText = $"DELETE FROM {feeds} WHERE account_id=$account AND id=$feed";
        command.AddValue(AccountParameter, account);
        command.AddValue(FeedParameter, id);
        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException("The subscription does not exist.");
    }

    public void CaptureTitle(string id, string title)
    {
        if (
            string.IsNullOrWhiteSpace(title)
            || !access.Allows(
                ResourceUri.InAccount(PluginProject.Id, access.Account, CollectionName, id),
                AccessMode.Write
            )
        )
            return;
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE {feeds} SET feed_title=$title WHERE account_id=$account AND id=$feed";
        command.AddValue("$title", title.Trim());
        command.AddValue(AccountParameter, access.Account);
        command.AddValue(FeedParameter, id);
        command.ExecuteNonQuery();
    }

    public IEnumerable<FeedRecord> ReadFeeds(FeedSelection selection)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT id, url, display_name, feed_title FROM {feeds}
            WHERE account_id = $account AND ($feed IS NULL OR id = $feed) AND id > $after
                AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
            ORDER BY id LIMIT $count
            """;
        command.AddValue(AccountParameter, access.Account);
        command.AddValue(
            "$allowed",
            access.ReadableChildren(Collection) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value
        );
        command.AddValue(FeedParameter, (object?)selection.FeedId ?? DBNull.Value);
        command.AddValue("$after", selection.AfterId);
        command.AddValue("$count", selection.Count);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            yield return new(
                reader.GetString(reader.GetOrdinal("id")),
                reader.GetString(reader.GetOrdinal("url")),
                reader.GetString(reader.GetOrdinal("display_name")),
                access.Account
            )
            {
                FeedTitle = reader.GetString(reader.GetOrdinal(FeedTitleColumn)),
            };
    }

    private FeedRecord? FindByUrl(DbConnection connection, DbTransaction transaction, string url)
    {
        using var find = connection.CreateCommand();
        find.Transaction = transaction;
        find.CommandText = $"SELECT id,display_name,feed_title FROM {feeds} WHERE account_id=$account AND url=$url";
        find.AddValue(AccountParameter, access.Account);
        find.AddValue("$url", url);
        using var row = find.ExecuteReader();
        if (!row.Read())
            return null;
        var id = row.GetString(0);
        access.Require(ResourceUri.InAccount(PluginProject.Id, access.Account, CollectionName, id), AccessMode.Read);
        return new FeedRecord(id, url, row.GetString(1), access.Account)
        {
            FeedTitle = row.GetString(row.GetOrdinal(FeedTitleColumn)),
        };
    }

    private FeedRecord? ReadRequest(DbConnection connection, DbTransaction transaction, string requestId)
    {
        if (string.IsNullOrEmpty(requestId))
            return null;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"SELECT id, url, display_name, feed_title FROM {feeds} WHERE account_id = $account AND request_id = $request";
        command.AddValue("$request", requestId);
        command.AddValue(AccountParameter, access.Account);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new(
                reader.GetString(reader.GetOrdinal("id")),
                reader.GetString(reader.GetOrdinal("url")),
                reader.GetString(reader.GetOrdinal("display_name")),
                access.Account
            )
            {
                FeedTitle = reader.GetString(reader.GetOrdinal(FeedTitleColumn)),
            }
            : null;
    }
}
