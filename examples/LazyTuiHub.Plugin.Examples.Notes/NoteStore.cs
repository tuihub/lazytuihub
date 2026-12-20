using System.Data.Common;
using System.Globalization;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.Examples.Notes;

internal sealed class NoteStore(PluginSqliteDatabase db, ResourceNode notesNode)
{
    private const int NoteIdLength = 8;
    private const int IdColumn = 0;
    private const int TitleColumn = 1;
    private const int BodyColumn = 2;
    private const string AccountParam = "$account";
    private const string IdParam = "$id";

    public static MigrationStep InitialMigration() =>
        MigrationStep.Sql(
            "20261220_01_notes",
            """
            CREATE TABLE notes (
                account_id TEXT NOT NULL,
                id TEXT NOT NULL,
                title TEXT NOT NULL,
                body TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                PRIMARY KEY (account_id, id)
            );
            CREATE INDEX idx_notes_by_space_updated ON notes(account_id, updated_at DESC);
            """
        );

    public IReadOnlyList<Note> List()
    {
        if (notesNode.ReadScope().IsEmpty)
            return [];

        using var conn = db.OpenScoped(notesNode);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, body, updated_at
            FROM notes
            WHERE account_id = $account
              AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
              AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
            ORDER BY updated_at DESC
            """;
        cmd.AddValues(
            (AccountParam, notesNode.CurrentSpace),
            ("$allowed", notesNode.ReadableChildrenJson()),
            ("$excluded", notesNode.ExcludedChildrenJson())
        );

        using var reader = cmd.ExecuteReader();
        var items = new List<Note>();
        while (reader.Read())
            items.Add(ReadNote(reader));
        return items;
    }

    public Note? Get(string id)
    {
        if (!TryResolveNoteNode(id, out var noteNode) || !noteNode.Allows(AccessMode.Read))
            return null;

        using var conn = db.OpenScoped(noteNode);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, body, updated_at
            FROM notes
            WHERE account_id = $account AND id = $id
            """;
        cmd.AddValues((AccountParam, noteNode.CurrentSpace), (IdParam, id));

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadNote(reader) : null;
    }

    public Note Add(string title, string body)
    {
        var id = Guid.NewGuid().ToString("N")[..NoteIdLength];
        var updated = DateTimeOffset.UtcNow;
        var noteNode = notesNode.Child(id);
        var space = noteNode.CurrentSpace;

        db.Transaction(noteNode, AccessMode.Write, (conn, tx) =>
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO notes(account_id, id, title, body, updated_at)
                VALUES ($account, $id, $title, $body, $updated)
                """;
            cmd.AddValues(
                (AccountParam, space),
                (IdParam, id),
                ("$title", title),
                ("$body", body),
                ("$updated", updated.ToString("O", CultureInfo.InvariantCulture))
            );
            cmd.ExecuteNonQuery();
        });

        return new(id, title, body, updated);
    }

    public bool Delete(string id)
    {
        if (!TryResolveNoteNode(id, out var noteNode))
            return false;

        var space = noteNode.CurrentSpace;
        var deleted = false;
        db.Transaction(noteNode, AccessMode.Write, (conn, tx) =>
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM notes WHERE account_id = $account AND id = $id";
            cmd.AddValues((AccountParam, space), (IdParam, id));
            deleted = cmd.ExecuteNonQuery() > 0;
        });
        return deleted;
    }

    private static Note ReadNote(DbDataReader reader) =>
        new(
            reader.GetString(IdColumn),
            reader.GetString(TitleColumn),
            reader.GetString(BodyColumn),
            reader.ReadUtc("updated_at")
        );

    private bool TryResolveNoteNode(string id, out ResourceNode noteNode)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            noteNode = notesNode;
            return false;
        }
        try
        {
            noteNode = notesNode.Child(id);
            return true;
        }
        catch (ArgumentException)
        {
            noteNode = notesNode;
            return false;
        }
    }
}
