using System.Diagnostics.CodeAnalysis;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Audio;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Bangumi;

internal sealed class BangumiAudioCatalog(string databasePath) : IAudioCatalog
{
    private const int CannotOpenDatabase = 14;
    private const int MusicSubjectType = 3;
    private const int SearchLimit = 25;
    private const string SubjectHost = "bgm.tv";

    public string ProviderId => "bangumi";
    public string DisplayName => "Bangumi Music & Drama";
    public bool IsAvailable => File.Exists(databasePath);
    public string StatusDetail =>
        IsAvailable
            ? $"Offline catalog ready ({Path.GetFileName(databasePath)})"
            : $"Missing offline catalog at {databasePath}";

    public Task<AudioCatalogMetadata[]> SearchAsync(string query, CancellationToken token) =>
        Task.Run(() => RunQuery(query, isLookup: false, token), token);

    public async Task<AudioCatalogMetadata> LookupAsync(string externalId, CancellationToken token) =>
        (await Task.Run(() => RunQuery(externalId, isLookup: true, token), token)).SingleOrDefault()
        ?? throw new KeyNotFoundException($"No Bangumi music/drama entry with ID '{externalId}'.");

    [SuppressMessage("Security", "CA2100", Justification = "Uses fixed static SQL queries with bound parameters only.")]
    private AudioCatalogMetadata[] RunQuery(string key, bool isLookup, CancellationToken token)
    {
        using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString()
        );
        try
        {
            connection.Open();
        }
        catch (SqliteException error) when (error.SqliteErrorCode == CannotOpenDatabase)
        {
            throw new InstanceUnavailableException(
                $"Cannot open Bangumi catalog at {databasePath}. Configure Audio:bangumi:Database or Games:bangumi:Database.",
                error
            );
        }

        var useFts = !isLookup && HasTable(connection, "subject_fts");
        using var command = connection.CreateCommand();
        command.CommandText = BuildSql(isLookup, useFts);
        command.Parameters.AddWithValue("$type", MusicSubjectType);
        command.Parameters.AddWithValue("$key", key);
        if (!isLookup)
            command.Parameters.AddWithValue("$limit", SearchLimit);

        using var reader = command.ExecuteReader();
        var items = new List<AudioCatalogMetadata>();
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            var id = reader.GetString(reader.GetOrdinal("id"));
            var uri = new UriBuilder("https", SubjectHost) { Path = $"subject/{id}" }
                .Uri
                .AbsoluteUri;
            items.Add(
                new AudioCatalogMetadata(
                    ProviderId: ProviderId,
                    ExternalId: id,
                    Title: reader.GetString(reader.GetOrdinal("name")),
                    SourceUri: uri,
                    AltTitle: ReadOptional(reader, "alt"),
                    Summary: ReadOptional(reader, "summary"),
                    ReleaseDate: ReadOptional(reader, "date")
                )
            );
        }
        return items.ToArray();
    }

    private static string BuildSql(bool isLookup, bool useFts)
    {
        if (isLookup)
        {
            return """
                SELECT CAST(id AS TEXT) AS id, name, nullif(name_cn, '') AS alt,
                       nullif(summary, '') AS summary, nullif(date, '') AS date
                FROM subject
                WHERE type = $type AND CAST(id AS TEXT) = $key
                """;
        }
        if (useFts)
        {
            return """
                SELECT CAST(s.id AS TEXT) AS id, s.name, nullif(s.name_cn, '') AS alt,
                       nullif(s.summary, '') AS summary, nullif(s.date, '') AS date
                FROM subject s
                WHERE s.type = $type
                  AND s.id IN (SELECT rowid FROM subject_fts WHERE subject_fts MATCH '"' || replace($key, '"', '""') || '"')
                ORDER BY s.name, s.id
                LIMIT $limit
                """;
        }
        return """
            SELECT CAST(id AS TEXT) AS id, name, nullif(name_cn, '') AS alt,
                   nullif(summary, '') AS summary, nullif(date, '') AS date
            FROM subject
            WHERE type = $type
              AND (instr(lower(name), lower($key)) > 0 OR instr(lower(COALESCE(name_cn, '')), lower($key)) > 0)
            ORDER BY name, id
            LIMIT $limit
            """;
    }

    private static bool HasTable(SqliteConnection connection, string tableName)
    {
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $name LIMIT 1";
        check.Parameters.AddWithValue("$name", tableName);
        return check.ExecuteScalar() is not null;
    }

    private static string? ReadOptional(SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }
}
