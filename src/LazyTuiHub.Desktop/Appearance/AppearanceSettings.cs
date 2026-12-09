using System.Text.Json;
using System.Text.Json.Serialization;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop;

public sealed class AppearanceSettings
{
    private readonly bool fixedPath;
    private string? filename;
    private AppearancePreferences current = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter<AppearanceDesignOption>(allowIntegerValues: false),
            new JsonStringEnumConverter<ColorMode>(allowIntegerValues: false),
        },
    };

    public AppearanceSettings(string? filename)
    {
        this.filename = filename;
        fixedPath = filename is not null;
    }

    public bool UseWorkspace(string? database)
    {
        if (fixedPath)
            return false;
        var path = database is null
            ? null
            : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(database))!, "desktop.json");
        if (string.Equals(filename, path, StringComparison.Ordinal))
            return false;
        filename = path;
        return true;
    }

    public AppearancePreferences Load()
    {
        if (filename is null)
            return current;
        try
        {
            current = JsonSerializer.Deserialize<AppearancePreferences>(File.ReadAllText(filename), JsonOptions)
                ?? throw new JsonException("Appearance settings must contain an object.");
            return current;
        }
        catch (FileNotFoundException)
        {
            return current;
        }
        catch (DirectoryNotFoundException)
        {
            return current;
        }
    }

    public void Save(AppearancePreferences preferences)
    {
        if (filename is null)
        {
            current = preferences;
            return;
        }
        var path = Path.GetFullPath(filename);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(preferences, JsonOptions));
            File.Move(temporary, path, overwrite: true);
            current = preferences;
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
