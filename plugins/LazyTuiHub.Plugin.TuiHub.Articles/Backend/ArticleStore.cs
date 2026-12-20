using System.Data;
using System.Data.Common;
using System.Globalization;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed class ArticleStore(PluginSqliteDatabase db, ResourceNode articlesNode)
{
    internal const string CollectionName = "articles";
    internal const string SearchTableName = "articles_search";
    private const string AccountParameter = "$account";
    private const string SourceParameter = "$source";
    private const string VisibilityFilter = """
        account_id = $account AND ($source IS NULL OR source = $source)
                AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
                AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
                AND ($read IS NULL OR is_read = $read)
                AND ($text IS NULL OR id IN (
                    SELECT id FROM articles_search
                    WHERE articles_search MATCH $text AND account = $account))
                AND ($since IS NULL OR julianday(published_at) >= julianday($since))
        """;
    private const string SourceCountsSql = $"""
        SELECT source, COUNT(*) AS article_count, SUM(CASE WHEN is_read=0 THEN 1 ELSE 0 END) AS unread_count
        FROM articles
        WHERE {VisibilityFilter}
        GROUP BY source
        ORDER BY source
        """;
    private const string CountSql = $"SELECT COUNT(*) FROM articles WHERE {VisibilityFilter}";
    private const string ReadArticlesSql = $"""
        SELECT sequence, id, account_id, source, entry_id, title, url, content, published_at, is_read
        FROM articles
        WHERE {VisibilityFilter}
          AND ($date IS NULL OR (coalesce(julianday(published_at),-1),sequence) < (coalesce(julianday($date),-1),$before))
        ORDER BY julianday(published_at) DESC, sequence DESC LIMIT $count
        """;

    private readonly ResourceNode articlesNode = articlesNode;
    private readonly SqliteFtsIndex search = new(db, SearchTableName);

    internal ResourceNode ArticlesNode => articlesNode;

    public ArticleRecord Save(ArticleDraft article) =>
        db.Transaction(articlesNode, AccessMode.Write, (connection, transaction) =>
        {
            var account = articlesNode.CurrentSpace;
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO articles(id, account_id, source, entry_id, title, url, content, published_at)
                VALUES (lower(hex(randomblob(16))), $account, $source, $entry, $title, $url, $content, $published)
                ON CONFLICT(account_id, source, entry_id) DO UPDATE SET
                    title = excluded.title, url = excluded.url, content = excluded.content,
                    published_at = excluded.published_at
                RETURNING sequence, id, is_read
                """;
            command.AddValue(AccountParameter, account);
            command.AddValue(SourceParameter, article.Source);
            command.AddValue("$entry", article.EntryId);
            command.AddValue("$title", article.Title);
            command.AddValue("$url", article.Url);
            command.AddValue("$content", article.Content);
            command.AddValue("$published", article.PublishedAt?.ToString("O", CultureInfo.InvariantCulture));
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
                connection,
                transaction,
                account,
                saved.Id,
                article.Title + "\n" + ArticleHtml.PlainText(article.Content)
            );
            return saved;
        });

    private void BindFilter(DbCommand command, ArticleQuery query)
    {
        command.AddValue(AccountParameter, articlesNode.CurrentSpace);
        command.AddValue("$allowed", articlesNode.ReadableChildrenJson());
        command.AddValue("$excluded", articlesNode.ExcludedChildrenJson());
        command.AddValue(SourceParameter, query.Source);
        command.AddValue("$read", query.Read);
        command.AddValue(
            "$text",
            query.Text is { } text ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : null
        );
        command.AddValue("$since", query.Since);
    }

    public IEnumerable<(string Source, int Articles, int Unread)> SourceCounts()
    {
        using var connection = db.OpenScoped(articlesNode);
        using var command = connection.CreateCommand();
        command.CommandText = SourceCountsSql;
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
        using var connection = db.OpenScoped(articlesNode);
        using var command = connection.CreateCommand();
        command.CommandText = CountSql;
        BindFilter(command, query);
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public IEnumerable<ArticleRecord> ReadArticles(ArticleQuery query)
    {
        using var connection = db.OpenScoped(articlesNode);
        using var command = connection.CreateCommand();
        command.CommandText = ReadArticlesSql;
        BindFilter(command, query);
        command.AddValue("$date", query.BeforeDate);
        command.AddValue("$before", query.BeforeSequence);
        command.AddValue("$count", query.Count);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            yield return ReadArticle(reader);
    }

    public ArticleRecord GetArticle(string id, bool? markRead = null)
    {
        var articleNode = articlesNode.Child(id);
        if (!articleNode.Allows(AccessMode.Read))
            throw new KeyNotFoundException("The article does not exist.");
        var account = articleNode.CurrentSpace;
        using var connection = markRead.HasValue ? db.Open(articleNode, AccessMode.Write) : db.OpenScoped(articleNode);
        using var command = connection.CreateCommand();
        if (markRead.HasValue)
        {
            command.AddValue("$state", markRead.Value);
            command.CommandText = """
                UPDATE articles SET is_read = $state WHERE account_id = $account AND id = $id
                RETURNING sequence, id, account_id, source, entry_id, title, url, content, published_at, is_read
                """;
        }
        else
            command.CommandText = """
                SELECT sequence, id, account_id, source, entry_id, title, url, content, published_at, is_read
                FROM articles WHERE account_id = $account AND id = $id
                """;
        command.AddValue(AccountParameter, account);
        command.AddValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadArticle(reader) : throw new KeyNotFoundException("The article does not exist.");
    }

    public IReadOnlyList<string> Search(string query)
    {
        var scope = articlesNode.ReadScope();
        return scope.IsEmpty
            ? []
            : search.Search(query, articlesNode.CurrentSpace, scope.IncludedIds, scope.ExcludedIds);
    }

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string query, int limit)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0 || limit <= 0)
            return [];
        var scope = articlesNode.ReadScope();
        if (scope.IsEmpty)
            return [];

        using var connection = db.OpenScoped(articlesNode);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, title, source
            FROM articles
            WHERE account_id = $account
              AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
              AND (
                title LIKE $like ESCAPE '\'
                OR id IN (
                    SELECT id FROM articles_search
                    WHERE articles_search MATCH $fts AND account = $account
                )
              )
            ORDER BY CASE WHEN title LIKE $like ESCAPE '\' THEN 0 ELSE 1 END,
                     julianday(published_at) DESC, sequence DESC
            LIMIT $limit
            """;
        command.AddValue(AccountParameter, articlesNode.CurrentSpace);
        command.AddValue("$allowed", articlesNode.ReadableChildrenJson());
        command.AddValue("$excluded", articlesNode.ExcludedChildrenJson());
        command.AddValue("$like", "%" + EscapeLike(trimmed) + "%");
        command.AddValue("$fts", "\"" + trimmed.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"*");
        command.AddValue("$limit", limit);
        using var reader = command.ExecuteReader();
        var hits = new List<PluginSearchHit>();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var title = reader.GetString(1);
            var source = reader.GetString(2);
            hits.Add(
                new(
                    "article",
                    title,
                    articlesNode.Child(id).ResolveUri(),
                    string.IsNullOrWhiteSpace(source) ? null : source
                )
            );
        }
        return hits;
    }

    private static string EscapeLike(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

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
                reader.ReadUtcOrNull("published_at")
            ),
            reader.GetBoolean(reader.GetOrdinal("is_read")),
            reader.GetString(reader.GetOrdinal("account_id"))
        );
}
