using System.Collections.ObjectModel;
using System.Text.Json;

namespace LazyTuiHub.Desktop.Connection;

public sealed class RecentConnections(string? filename)
{
    public ObservableCollection<RecentConnection> Items { get; } = [];

    public void Load()
    {
        if (filename is null || !File.Exists(filename))
            return;
        var items = JsonSerializer.Deserialize<RecentConnection[]>(File.ReadAllText(filename))
            ?? throw new JsonException("Recent connections must contain a list.");
        foreach (var item in items)
            Items.Add(item);
    }

    public void Remember(RecentConnection item)
    {
        var previous = Items.FirstOrDefault(value =>
            string.Equals(value.Target, item.Target, StringComparison.Ordinal) && value.IsRemote == item.IsRemote
        );
        if (previous is not null)
            Items.Remove(previous);
        Items.Insert(0, item);
        Save();
    }

    public void Remove(RecentConnection item)
    {
        Items.Remove(item);
        Save();
    }

    private void Save()
    {
        if (filename is null)
            return;
        var path = Path.GetFullPath(filename);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(Items));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
