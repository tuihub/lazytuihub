using System.Data.Common;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed partial class GameLibrary
{
    private Dictionary<string, string> ReadOverrides(DbConnection connection, DbTransaction tx, string id)
    {
        using var command = Command(
            connection,
            tx,
            $"SELECT field,value FROM {overrides} WHERE account=$account AND game=$id",
            (GameId, id)
        );
        using var reader = command.ExecuteReader();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read())
            result.Add(reader.GetString(0), reader.GetString(1));
        return result;
    }

    public void SetField(string id, string field, string? value)
    {
        db.TransactionScoped(
            (connection, tx) =>
            {
                _ = Get(connection, tx, id, AccessMode.Write);
                SaveField(connection, tx, id, field, value);
            }
        );
        NotifyChanged("metadata");
    }

    public void UpdateMetadata(
        string id,
        string? title,
        IReadOnlyList<string>? categories,
        IReadOnlyDictionary<string, string?>? fields
    )
    {
        if (title is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
        db.TransactionScoped(
            (connection, tx) =>
            {
                var current = Get(connection, tx, id, AccessMode.Write);
                if (title is not null || categories is not null)
                {
                    var updated = current with
                    {
                        Title = title is not null ? title.Trim() : current.Title,
                        Categories = categories is not null
                            ? categories
                                .Where(category => !string.IsNullOrWhiteSpace(category))
                                .Select(category => category.Trim())
                                .Distinct(StringComparer.Ordinal)
                                .Order(StringComparer.Ordinal)
                                .ToArray()
                            : current.Categories,
                    };
                    SaveEntry(connection, tx, updated);
                }
                if (fields is not null)
                    foreach (var pair in fields)
                        SaveField(connection, tx, id, pair.Key, pair.Value);
            }
        );
        NotifyChanged("metadata");
    }

    private void SaveField(DbConnection connection, DbTransaction tx, string id, string field, string? value)
    {
        if (!GameField.IsEditable(field))
            throw new ArgumentException("Unknown metadata field.", nameof(field));
        using var cmd = Command(
            connection,
            tx,
            string.IsNullOrWhiteSpace(value)
                ? $"DELETE FROM {overrides} WHERE account=$account AND game=$id AND field=$field"
                : $"""
                INSERT INTO {overrides}(account,game,field,value) VALUES ($account,$id,$field,$value)
                ON CONFLICT(account,game,field) DO UPDATE SET value=excluded.value
                """,
            (GameId, id),
            ("$field", field),
            ("$value", value)
        );
        cmd.ExecuteNonQuery();
    }

    public void Unlink(string id, string provider, string external)
    {
        db.TransactionScoped(
            (connection, tx) =>
            {
                _ = Get(connection, tx, id, AccessMode.Write);
                using var cmd = Command(
                    connection,
                    tx,
                    $"DELETE FROM {sources} WHERE account=$account AND game=$id AND provider=$provider AND external_id=$external",
                    (GameId, id),
                    ("$provider", provider),
                    ("$external", external)
                );
                cmd.ExecuteNonQuery();
            }
        );
        NotifyChanged("unlink");
    }

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string query, int limit)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0 || limit <= 0 || db.ReadableChildren(Collection) is { Length: 0 })
            return [];
        return Shelf()
            .Where(item => MatchesGameQuery(item, trimmed))
            .OrderByDescending(item => item.Title.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(item => item.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(ToGameSearchHit)
            .ToArray();
    }

    private static bool MatchesGameQuery(GameShelfItem item, string query) =>
        item.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || item.Aliases.Any(alias => alias.Contains(query, StringComparison.OrdinalIgnoreCase))
        || item.Categories.Any(category => category.Contains(query, StringComparison.OrdinalIgnoreCase))
        || (
            !string.IsNullOrWhiteSpace(item.Developers)
            && item.Developers.Contains(query, StringComparison.OrdinalIgnoreCase)
        );

    private static PluginSearchHit ToGameSearchHit(GameShelfItem item)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Developers))
            parts.Add(item.Developers);
        if (!string.IsNullOrWhiteSpace(item.Released))
            parts.Add(item.Released);
        if (item.Categories.Length > 0)
            parts.Add(string.Join(", ", item.Categories));
        var subtitle = parts.Count > 0 ? string.Join(" · ", parts) : item.Summary;
        return new(
            "game",
            item.Title,
            $"/plugins/{PluginProject.Id}/games/all?game={Uri.EscapeDataString(item.Id)}",
            subtitle
        );
    }
}
