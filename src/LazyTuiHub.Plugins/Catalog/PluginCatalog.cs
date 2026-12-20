using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

internal sealed class PluginCatalog(SqliteDatabase database)
{
    private const string IdParameter = "$id";
    private static JsonSerializerOptions Json => WorkflowJson.Options;

    public IReadOnlyList<PluginRecord> Read()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT specification, enabled, settings, declaration FROM _sys_plugin_catalog ORDER BY id";
        using var reader = command.ExecuteReader();
        var result = new List<PluginRecord>();
        while (reader.Read())
            result.Add(
                new(
                    JsonSerializer.Deserialize<PluginSpec>(reader.GetString(0), Json)!,
                    reader.GetBoolean(1),
                    JsonSerializer.Deserialize<JsonElement>(reader.GetString(reader.GetOrdinal("settings"))),
                    JsonSerializer.Deserialize<PluginDeclaration>(
                        reader.GetString(reader.GetOrdinal("declaration")),
                        Json
                    )!
                )
            );
        return result;
    }

    public void Observe(PluginSpec spec, bool present)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO _sys_plugin_catalog(id, specification, enabled, settings, declaration)
            VALUES ($id, $spec, 1, '{}', $empty)
            ON CONFLICT(id) DO UPDATE SET specification = excluded.specification WHERE $present
            """;
        command.Parameters.AddWithValue(IdParameter, spec.Id);
        command.Parameters.AddWithValue("$present", present);
        command.Parameters.AddWithValue("$spec", JsonSerializer.Serialize(spec, Json));
        command.Parameters.AddWithValue("$empty", JsonSerializer.Serialize(PluginDeclaration.Empty, Json));
        command.ExecuteNonQuery();
    }

    public void SetEnabled(string id, bool enabled)
    {
        var record = Read().Single(item => string.Equals(item.Spec.Id, id, StringComparison.Ordinal));
        if (record.Spec.Required && !enabled)
            throw new InvalidOperationException($"Core plugin '{id}' cannot be disabled.");
        Update(id, "enabled", enabled ? "1" : "0");
    }

    public void SetSettings(string id, JsonElement settings) => Update(id, "settings", settings.GetRawText());

    public void Declare(string id, PluginDeclaration declaration) =>
        Update(id, "declaration", JsonSerializer.Serialize(declaration, Json));

    public bool Remove(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM _sys_plugin_catalog WHERE id = $id";
        command.Parameters.AddWithValue(IdParameter, id);
        return command.ExecuteNonQuery() > 0;
    }

    public void Contributions(PluginRegistration registration)
    {
        var current = Read().Single(record => string.Equals(record.Spec.Id, registration.Id, StringComparison.Ordinal));
        Declare(
            registration.Id,
            current.Declaration with
            {
                DataTypes = registration.DataTypes.ToArray(),
                Commands = registration.CapabilityTargets.Keys.ToArray(),
                Tasks = registration.Tasks.Select(task => new DeclaredTask(task.Id, task.Workflows)).ToArray(),
                Pages = registration.Pages.ToArray(),
            }
        );
    }

    private void Update(string id, string column, string value)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        switch (column)
        {
            case "enabled":
                command.CommandText = "UPDATE _sys_plugin_catalog SET enabled = $value WHERE id = $id";
                break;
            case "settings":
                command.CommandText = "UPDATE _sys_plugin_catalog SET settings = $value WHERE id = $id";
                break;
            case "declaration":
                command.CommandText = "UPDATE _sys_plugin_catalog SET declaration = $value WHERE id = $id";
                break;
            default:
                throw new ArgumentException("Unknown catalog column.", nameof(column));
        }
        command.Parameters.AddWithValue(IdParameter, id);
        command.Parameters.AddWithValue("$value", value);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException($"Unknown plugin '{id}'.");
    }
}
