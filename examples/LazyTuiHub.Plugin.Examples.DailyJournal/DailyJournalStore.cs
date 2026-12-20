using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.Json;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalStore
{
    public const string EntriesCollection = "entries";
    public const string LogsCollection = "llm_logs";
    public const string SearchTable = "entries_search";

    private const string OpenRouterConfigCollection = "openrouter";
    private const string OpenRouterConfigKey = "default";
    private const string AccountParam = "$account";
    private const string DateParam = "$date";
    private const string AllowedParam = "$allowed";
    private const string ExcludedParam = "$excluded";
    private const string MarkdownExtension = ".md";
    private const int LogRetentionDays = 7;
    private const int PreviewMaxLength = 120;

    private static readonly TimeSpan LogRetention = TimeSpan.FromDays(LogRetentionDays);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PluginSqliteDatabase db;
    private readonly SqliteKvStore kv;
    private readonly SqliteSpaceKvStore userKv;
    private readonly IPluginAccess access;
    private readonly SqliteFtsIndex searchIndex;
    private readonly IConfiguration configuration;
    private readonly DailyJournalOptions options;
    private readonly string dataDirectory;

    public DailyJournalStore(
        PluginSqliteDatabase db,
        SqliteKvStore kv,
        IPluginAccess access,
        IConfiguration configuration,
        DailyJournalOptions options,
        string dataDirectory
    )
    {
        this.db = db;
        this.kv = kv;
        userKv = kv.Scoped(access);
        this.access = access;
        searchIndex = new(db, SearchTable);
        this.configuration = configuration;
        this.options = options;
        this.dataDirectory = dataDirectory;
    }

    public static MigrationStep InitialMigration()
    {
        var searchSql = SqliteFtsIndex.CreateTableSql(SearchTable);
        return MigrationStep.Sql(
            "20261219_01_daily_journal",
            $"""
            CREATE TABLE entries (
                account_id TEXT NOT NULL,
                entry_date TEXT NOT NULL,
                title TEXT NOT NULL,
                summary TEXT NOT NULL,
                model TEXT NOT NULL,
                used_llm INTEGER NOT NULL,
                activities_json TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                PRIMARY KEY (account_id, entry_date)
            );
            CREATE INDEX idx_entries_by_space_updated ON entries(account_id, updated_at DESC);
            {searchSql};
            """
        );
    }

    public JournalEntry Save(SummarizedJournalDraft draft)
    {
        var space = access.CurrentSpace;
        var updatedAt = DateTimeOffset.UtcNow;
        var activitiesJson = JsonSerializer.Serialize(draft.Activities, JsonOptions);
        var updatedText = updatedAt.ToString("O", CultureInfo.InvariantCulture);
        var searchText = BuildSearchText(draft);

        db.Transaction(
            access,
            EntriesCollection,
            AccessMode.Write,
            (connection, transaction) =>
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO entries (
                        account_id, entry_date, title, summary, model, used_llm, activities_json, updated_at
                    )
                    VALUES ($account, $date, $title, $summary, $model, $usedLlm, $activities, $updated)
                    ON CONFLICT(account_id, entry_date) DO UPDATE SET
                        title = excluded.title,
                        summary = excluded.summary,
                        model = excluded.model,
                        used_llm = excluded.used_llm,
                        activities_json = excluded.activities_json,
                        updated_at = excluded.updated_at
                    """;
                command.AddValues(
                    (AccountParam, space),
                    (DateParam, draft.Date),
                    ("$title", draft.Title),
                    ("$summary", draft.Summary),
                    ("$model", draft.Model),
                    ("$usedLlm", draft.UsedLlm ? 1 : 0),
                    ("$activities", activitiesJson),
                    ("$updated", updatedText)
                );
                command.ExecuteNonQuery();
                searchIndex.Index(connection, transaction, space, draft.Date, searchText);
            },
            itemId: draft.Date
        );

        RecordLlmLog(draft, updatedAt);
        var entry = new JournalEntry(
            draft.Date,
            draft.Title,
            draft.Summary,
            draft.Model,
            draft.UsedLlm,
            draft.Activities,
            updatedAt,
            access.ResourceUriFor(EntriesCollection, draft.Date)
        );
        ExportMarkdown(space, entry);
        return entry;
    }

    public JournalEntry? GetVisible(string dateKey)
    {
        var normalized = DailyJournalDates.ParseOrToday(dateKey);
        using var connection = db.Open(access, EntriesCollection, AccessMode.Read, normalized);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT entry_date, title, summary, model, used_llm, activities_json, updated_at
            FROM entries
            WHERE account_id = $account AND entry_date = $date
            """;
        command.AddValues((AccountParam, access.CurrentSpace), (DateParam, normalized));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadEntry(reader) : null;
    }

    public IReadOnlyList<JournalEntry> ListVisible()
    {
        var scope = access.ReadScope(EntriesCollection);
        if (scope.IsEmpty)
            return [];

        using var connection = db.OpenScoped(access);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT entry_date, title, summary, model, used_llm, activities_json, updated_at
            FROM entries
            WHERE account_id = $account
              AND ($allowed IS NULL OR entry_date IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR entry_date NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY entry_date DESC
            """;
        command.AddValues(
            (AccountParam, access.CurrentSpace),
            (AllowedParam, access.ReadableChildrenJson(EntriesCollection)),
            (ExcludedParam, access.ExcludedChildrenJson(EntriesCollection))
        );
        return ReadEntries(command);
    }

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string query, int limit)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0 || limit <= 0)
            return [];
        var scope = access.ReadScope(EntriesCollection);
        if (scope.IsEmpty)
            return [];

        var matchedDates = searchIndex.Search(
            BuildFtsQuery(trimmed),
            access.CurrentSpace,
            scope.IncludedIds,
            scope.ExcludedIds
        );
        var entries = LoadSearchMatches(matchedDates, trimmed, limit);
        return entries
            .Take(limit)
            .Select(entry => new PluginSearchHit(
                "journal",
                entry.Title,
                access.ResourceUriFor(EntriesCollection, entry.Date),
                CreatePreview(entry.Summary)
            ))
            .ToArray();
    }

    public OpenRouterSettings ConfigureOpenRouter(string apiKey, string? model)
    {
        access.Require(EntriesCollection, AccessMode.Write);
        var trimmedKey = apiKey.Trim();
        var normalizedModel = string.IsNullOrWhiteSpace(model) ? null : model.Trim();
        kv.Put(
            OpenRouterConfigCollection,
            OpenRouterConfigKey,
            new StoredOpenRouterConfig(trimmedKey.Length == 0 ? null : trimmedKey, normalizedModel)
        );
        return ResolveOpenRouterSettings();
    }

    public OpenRouterSettings ResolveOpenRouterSettings()
    {
        var stored = kv.Get<StoredOpenRouterConfig>(OpenRouterConfigCollection, OpenRouterConfigKey)?.Value;
        var apiKey = FirstNonEmpty(
            stored?.ApiKey,
            configuration["DailyJournal:ApiKey"],
            configuration["OPENROUTER_API_KEY"]
        );
        var model = FirstNonEmpty(stored?.Model, configuration["DailyJournal:Model"], options.DefaultModel)
            ?? options.DefaultModel;
        var baseUrl = (
            FirstNonEmpty(configuration["DailyJournal:BaseUrl"], options.BaseUrl) ?? options.BaseUrl
        ).TrimEnd('/');
        return new(baseUrl, model, apiKey);
    }

    public int PurgeExports()
    {
        access.Require(EntriesCollection, AccessMode.Write);
        var spaceDir = Path.Combine(dataDirectory, access.CurrentSpace);
        if (!Directory.Exists(spaceDir))
            return 0;

        var deleted = 0;
        foreach (var file in Directory.EnumerateFiles(spaceDir, "*" + MarkdownExtension, SearchOption.TopDirectoryOnly))
        {
            File.Delete(file);
            deleted++;
        }
        return deleted;
    }

    private void RecordLlmLog(SummarizedJournalDraft draft, DateTimeOffset now)
    {
        if (!userKv.Allows(LogsCollection, AccessMode.Write))
            return;
        userKv.DeleteExpired(LogsCollection, now);
        var key = $"{draft.Date}:{now.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)}";
        userKv.Put(
            LogsCollection,
            key,
            new JournalLlmLog(draft.Date, draft.Model, draft.UsedLlm, draft.Activities.Count, now),
            expiresAt: now.Add(LogRetention),
            now: now
        );
    }

    private void ExportMarkdown(string space, JournalEntry entry)
    {
        var spaceDir = Path.Combine(dataDirectory, space);
        Directory.CreateDirectory(spaceDir);
        var path = Path.Combine(spaceDir, entry.Date + MarkdownExtension);
        var markdown = new StringBuilder();
        markdown.Append("# ").AppendLine(entry.Title);
        markdown.AppendLine();
        markdown.AppendLine(entry.Summary);
        if (entry.Activities.Count > 0)
        {
            markdown.AppendLine();
            markdown.AppendLine("## Activities");
            foreach (var activity in entry.Activities)
                markdown.Append("- [").Append(activity.Source).Append("] ").AppendLine(activity.Title);
        }
        File.WriteAllText(path, markdown.ToString(), new UTF8Encoding(false));
    }

    private List<JournalEntry> LoadSearchMatches(IReadOnlyList<string> ftsDates, string query, int limit)
    {
        var byDate = new Dictionary<string, JournalEntry>(StringComparer.Ordinal);
        var ordered = new List<JournalEntry>();
        ordered.AddRange(LoadEntriesByDates(ftsDates, limit).Where(entry => byDate.TryAdd(entry.Date, entry)));

        if (ordered.Count >= limit)
            return ordered;

        foreach (var entry in SearchByLike(query, limit).Where(entry => byDate.TryAdd(entry.Date, entry)))
        {
            ordered.Add(entry);
            if (ordered.Count >= limit)
                break;
        }
        return ordered;
    }

    private List<JournalEntry> LoadEntriesByDates(IReadOnlyList<string> dates, int limit)
    {
        if (dates.Count == 0)
            return [];

        var batch = dates.Take(limit).ToArray();
        using var connection = db.OpenScoped(access);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT entry_date, title, summary, model, used_llm, activities_json, updated_at
            FROM entries
            WHERE account_id = $account
              AND entry_date IN (SELECT value FROM json_each($dates))
            ORDER BY entry_date DESC
            """;
        command.AddValues((AccountParam, access.CurrentSpace), ("$dates", JsonSerializer.Serialize(batch)));
        return ReadEntries(command);
    }

    private List<JournalEntry> SearchByLike(string query, int limit)
    {
        using var connection = db.OpenScoped(access);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT entry_date, title, summary, model, used_llm, activities_json, updated_at
            FROM entries
            WHERE account_id = $account
              AND ($allowed IS NULL OR entry_date IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR entry_date NOT IN (SELECT value FROM json_each($excluded)))
              AND (
                entry_date LIKE $like ESCAPE '\'
                OR title LIKE $like ESCAPE '\'
                OR summary LIKE $like ESCAPE '\'
              )
            ORDER BY entry_date DESC
            LIMIT $limit
            """;
        command.AddValues(
            (AccountParam, access.CurrentSpace),
            (AllowedParam, access.ReadableChildrenJson(EntriesCollection)),
            (ExcludedParam, access.ExcludedChildrenJson(EntriesCollection)),
            ("$like", "%" + EscapeLike(query) + "%"),
            ("$limit", limit)
        );
        return ReadEntries(command);
    }

    private List<JournalEntry> ReadEntries(DbCommand command)
    {
        using var reader = command.ExecuteReader();
        var entries = new List<JournalEntry>();
        while (reader.Read())
            entries.Add(ReadEntry(reader));
        return entries;
    }

    private JournalEntry ReadEntry(DbDataReader reader)
    {
        var date = reader.GetString(0);
        var title = reader.GetString(1);
        var summary = reader.GetString(2);
        var model = reader.GetString(3);
        var usedLlm = reader.GetInt64(4) != 0;
        var activitiesJson = reader.GetString(5);
        var updatedAt = reader.ReadUtc("updated_at");
        var activities = JsonSerializer.Deserialize<List<JournalActivityItem>>(activitiesJson, JsonOptions) ?? [];
        return new(
            date,
            title,
            summary,
            model,
            usedLlm,
            activities,
            updatedAt,
            access.ResourceUriFor(EntriesCollection, date)
        );
    }

    private static string BuildSearchText(SummarizedJournalDraft draft)
    {
        var parts = new List<string> { draft.Date, draft.Title, draft.Summary };
        foreach (var item in draft.Activities)
        {
            parts.Add(item.Title);
            if (!string.IsNullOrWhiteSpace(item.Detail))
                parts.Add(item.Detail);
        }
        return string.Join('\n', parts);
    }

    private static string BuildFtsQuery(string query) =>
        "\"" + query.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"*";

    private static string EscapeLike(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static string? CreatePreview(string summary)
    {
        var compact = summary.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (compact.Length == 0)
            return null;
        return compact.Length <= PreviewMaxLength ? compact : compact[..PreviewMaxLength] + "...";
    }

    private static string? FirstNonEmpty(params string?[] candidates) =>
        candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate))?.Trim();
}
