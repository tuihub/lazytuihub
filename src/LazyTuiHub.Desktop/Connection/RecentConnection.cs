namespace LazyTuiHub.Desktop.Connection;

public sealed record RecentConnection(string Target, bool IsRemote, string Username)
{
    public string Title => IsRemote ? Target : Path.GetFileName(Target);
    public string Description => IsRemote ? $"Remote HTTPS server · {Username}".TrimEnd(' ', '·') : Target;
}
