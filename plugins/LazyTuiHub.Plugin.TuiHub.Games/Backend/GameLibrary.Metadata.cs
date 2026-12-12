using System.Data.Common;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed partial class GameLibrary
{
    private Dictionary<string, string> ReadOverrides(DbConnection db, DbTransaction tx, string id)
    {
        using var command = Command(
            db,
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
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        _ = Get(db, tx, id, AccessMode.Write);
        SaveField(db, tx, id, field, value);
        tx.Commit();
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
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        var current = Get(db, tx, id, AccessMode.Write);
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
            SaveEntry(db, tx, updated);
        }
        if (fields is not null)
            foreach (var pair in fields)
                SaveField(db, tx, id, pair.Key, pair.Value);
        tx.Commit();
    }

    private void SaveField(DbConnection db, DbTransaction tx, string id, string field, string? value)
    {
        if (!GameField.IsEditable(field))
            throw new ArgumentException("Unknown metadata field.", nameof(field));
        using var cmd = Command(
            db,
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
        storage.Write(database, (db, tx) =>
        {
            _ = Get(db, tx, id, AccessMode.Write);
            using var cmd = Command(
                db,
                tx,
                $"DELETE FROM {sources} WHERE account=$account AND game=$id AND provider=$provider AND external_id=$external",
                (GameId, id),
                ("$provider", provider),
                ("$external", external)
            );
            cmd.ExecuteNonQuery();
            return new BusinessChange<bool>(
                true,
                [],
                [],
                [new(new(provider + ".game", external, access.Account), Reference(id), "describes")]
            );
        });
    }
}
