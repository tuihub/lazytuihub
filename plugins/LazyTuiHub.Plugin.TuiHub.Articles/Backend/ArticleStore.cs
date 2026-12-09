using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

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
internal sealed class ArticleStore
{
    private const string CollectionName = "articles";
    private const string SourceParameter = "$source";
    private readonly IConnectionSource database;
    private readonly BusinessStorage submissions;
    private readonly ResourceAccess access;
    private string Collection => ResourceUri.InAccount(PluginProject.Id, access.Account, CollectionName);
    private readonly ISqliteSearch search;
    private readonly DaoTable searchTable;
    private readonly string articles;

    public ArticleStore(DaoScope daos, BusinessStorage submissions, ResourceAccess access)
    {
        database = daos.Get<IConnectionSource>("database");
        this.submissions = submissions;
        this.access = access;
        search = daos.Get<ISqliteSearch>("search");
        searchTable = daos.Table("article_search");
        articles = DaoNames.Table(daos.Table(CollectionName));
        search.CreateTable(searchTable);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE TABLE IF NOT EXISTS {articles} (
                sequence INTEGER PRIMARY KEY,
                id TEXT UNIQUE NOT NULL,
                account_id TEXT NOT NULL,
                source TEXT NOT NULL,
                entry_id TEXT NOT NULL,
                title TEXT NOT NULL,
                url TEXT NOT NULL,
                content TEXT NOT NULL,
                published_at TEXT,
                is_read INTEGER NOT NULL DEFAULT 0,
                UNIQUE(account_id, source, entry_id)
            );
            CREATE INDEX IF NOT EXISTS {DaoNames.Index(
                daos.Table(CollectionName),
                "by_source"
            )} ON {articles}(account_id, source, sequence);
            """;
        command.ExecuteNonQuery();
    }

    public ArticleRecord Save(ArticleDraft article, DataReference? origin) =>
        submissions.Write(database, (connection, transaction) =>
        {
            access.Require(Collection, AccessMode.Write);
            var account = access.Account;
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"""
                INSERT INTO {articles}(id, account_id, source, entry_id, title, url, content, published_at)
                VALUES (lower(hex(randomblob(16))), $account, $source, $entry, $title, $url, $content, $published)
                ON CONFLICT(account_id, source, entry_id) DO UPDATE SET
                    title = excluded.title, url = excluded.url, content = excluded.content,
                    published_at = excluded.published_at
                RETURNING sequence, id, is_read
                """;
            command.AddValue("$account", account);
            command.AddValue(SourceParameter, article.Source);
            command.AddValue("$entry", article.EntryId);
            command.AddValue("$title", article.Title);
            command.AddValue("$url", article.Url);
            command.AddValue("$content", article.Content);
            command.AddValue(
                "$published",
                (object?)article.PublishedAt?.ToString("O", CultureInfo.InvariantCulture) ?? DBNull.Value
            );
            ArticleRecord saved;
            using (var reader = command.ExecuteReader())
            {
                reader.Read();
                saved = new(
                    reader.GetInt64(reader.GetOrdinal("sequence")),
                    reader.GetString(reader.GetOrdinal("id")),
                    article,
                    reader.GetBoolean(reader.GetOrdinal("is_read")),
                    account
                );
            }
            search.Index(
                searchTable,
                saved.Id,
                article.Title + "\n" + HtmlArticleSanitizer.PlainText(article.Content),
                transaction,
                account
            );
            return new BusinessChange<ArticleRecord>(
                saved,
                origin is null ? [saved.Reference] : [origin, saved.Reference],
                origin is null ? [] : [new(origin, saved.Reference, "contains")]
            );
        });

    private string VisibilityFilter =>
        $"""
            account_id = $account AND ($source IS NULL OR source = $source)
                    AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
                    AND ($read IS NULL OR is_read = $read)
                    AND ($text IS NULL OR id IN (
                        SELECT id FROM {DaoNames.Table(searchTable)}
                        WHERE {DaoNames.Table(searchTable)} MATCH $text AND account = $account))
                    AND ($since IS NULL OR julianday(published_at) >= julianday($since))
            """;

    private void BindFilter(DbCommand command, ArticleQuery query)
    {
        command.AddValue("$account", access.Account);
        command.AddValue("$allowed", ScopeParameter());
        command.AddValue(SourceParameter, (object?)query.Source ?? DBNull.Value);
        command.AddValue("$read", query.Read is { } read ? read : DBNull.Value);
        command.AddValue(
            "$text",
            query.Text is { } text ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : DBNull.Value
        );
        command.AddValue("$since", (object?)query.Since ?? DBNull.Value);
    }

    public IEnumerable<(string Source, int Articles, int Unread)> SourceCounts()
    {
        using var db = database.Open();
        using var command = db.CreateCommand();
        command.CommandText =
            $"SELECT source, COUNT(*) AS article_count, SUM(CASE WHEN is_read=0 THEN 1 ELSE 0 END) AS unread_count FROM {articles} WHERE {VisibilityFilter} GROUP BY source ORDER BY source";
        BindFilter(command, new ArticleQuery());
        using var reader = command.ExecuteReader();
        while (reader.Read())
            yield return (
                reader.GetString("source"),
                reader.GetInt32("article_count"),
                reader.GetInt32("unread_count")
            );
    }

    public int Count(ArticleQuery query)
    {
        using var db = database.Open();
        using var command = db.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {articles} WHERE {VisibilityFilter}";
        BindFilter(command, query);
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public IEnumerable<ArticleRecord> ReadArticles(ArticleQuery query)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT sequence, id, account_id, source, entry_id, title, url, content, published_at, is_read
            FROM {articles} WHERE {VisibilityFilter}
                AND ($date IS NULL OR (coalesce(julianday(published_at),-1),sequence) < (coalesce(julianday($date),-1),$before))
            ORDER BY julianday(published_at) DESC, sequence DESC LIMIT $count
            """;
        BindFilter(command, query);
        command.AddValue("$date", (object?)query.BeforeDate ?? DBNull.Value);
        command.AddValue("$before", query.BeforeSequence);
        command.AddValue("$count", query.Count);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            yield return ReadArticle(reader);
    }

    public ArticleRecord GetArticle(string id, bool? markRead = null)
    {
        var uri = ResourceUri.InAccount(PluginProject.Id, access.Account, CollectionName, id);
        access.Require(uri, markRead.HasValue ? AccessMode.Read | AccessMode.Write : AccessMode.Read);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        if (markRead.HasValue)
        {
            command.AddValue("$state", markRead.Value);
            command.CommandText = $"""
                UPDATE {articles} SET is_read = $state WHERE account_id = $account AND id = $id
                RETURNING sequence, id, account_id, source, entry_id, title, url, content, published_at, is_read
                """;
        }
        else
            command.CommandText = $"""
                SELECT sequence, id, account_id, source, entry_id, title, url, content, published_at, is_read
                FROM {articles} WHERE account_id = $account AND id = $id
                """;
        command.AddValue("$account", access.Account);
        command.AddValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadArticle(reader) : throw new KeyNotFoundException("The article does not exist.");
    }

    public IReadOnlyList<string> Search(string query) =>
        search.Search(searchTable, query, access.Account, access.ReadableChildren(Collection));

    private object ScopeParameter() =>
        access.ReadableChildren(Collection) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;

    private static ArticleRecord ReadArticle(DbDataReader reader) =>
        new(
            reader.GetInt64(reader.GetOrdinal("sequence")),
            reader.GetString(reader.GetOrdinal("id")),
            new(
                reader.GetString(reader.GetOrdinal("source")),
                reader.GetString(reader.GetOrdinal("entry_id")),
                reader.GetString(reader.GetOrdinal("title")),
                reader.GetString(reader.GetOrdinal("url")),
                reader.GetString(reader.GetOrdinal("content")),
                reader.IsDBNull(reader.GetOrdinal("published_at"))
                    ? null
                    : DateTimeOffset.Parse(
                        reader.GetString(reader.GetOrdinal("published_at")),
                        CultureInfo.InvariantCulture
                    )
            ),
            reader.GetBoolean(reader.GetOrdinal("is_read")),
            reader.GetString(reader.GetOrdinal("account_id"))
        );
}
