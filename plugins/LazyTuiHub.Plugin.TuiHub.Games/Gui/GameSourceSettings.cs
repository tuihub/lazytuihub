using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed class GameSourceSettings(GameOperations games) : IWorkspacePage, IInteractiveWorkspaceAction
{
    private const string FolderField = "folder";

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        List<UiAction> actions = [];
        if (games.CanManageSources)
        {
            foreach (var platform in games.Platforms)
                actions.Add(
                    new(
                        "bind/" + platform.Id,
                        "Connect " + platform.Id,
                        platform.UsesToken ? [new("token", platform.CredentialLabel, true)] : null
                    )
                );
            foreach (var scanner in games.InstallationScanners.Select(s => s.Id))
                actions.Add(
                    new(
                        "scan/" + scanner,
                        "Scan Folder · " + ScannerTitle(scanner),
                        [new(FolderField, "Folder", Kind: FolderField)]
                    )
                );
        }
        var origins = games.CanViewSources ? games.Connections() : [];
        var accounts = origins.Where(o => !o.Local).Select(Row).ToList();
        foreach (
            var id in games
                .Platforms.Select(p => p.Id)
                .Where(id =>
                    !origins.Any(o => !o.Local && o.Connected && o.Provider.Equals(id, StringComparison.Ordinal))
                )
        )
        {
            var bind = actions.FirstOrDefault(a => a.Id.Equals("bind/" + id, StringComparison.Ordinal));
            accounts.Add(
                new(
                    "provider/" + id,
                    DisplayName(id),
                    "Not connected",
                    bind is null ? [] : [bind with { Title = "Connect Account" }],
                    "person.crop.circle",
                    Connected: false
                )
            );
        }
        return Task.FromResult(
            new UiPageContent(
                [],
                "No sources available.",
                actions,
                Sections:
                [
                    new("Online game accounts", accounts),
                    new("Local scan folders", origins.Where(o => o.Local).Select(Row).ToArray()),
                ]
            )
        );
    }

    private static string DisplayName(string id) =>
        id switch
        {
            "steam" => "Steam",
            "vndb" => "VNDB",
            "bangumi" => "Bangumi",
            _ => id,
        };

    internal static string ScannerTitle(string scanner) =>
        scanner switch
        {
            "discover" => "Game detection",
            "steam" => "Steam library",
            "folder" => "Folder names",
            _ => scanner,
        };

    private UiRecord Row(GameOrigin origin)
    {
        List<UiAction> actions = [];
        if (games.CanManageSources && origin.Connected)
        {
            if (!origin.Local)
                actions.Add(new("sync", "Sync"));
            else if (
                origin.CurrentDevicePath is not null
                && games.InstallationScanners.Any(s => s.Id.Equals(origin.Provider, StringComparison.Ordinal))
            )
                actions.Add(new("rescan", "Scan Again"));
            actions.Add(
                new("disconnect", "Disconnect", DataLossNotice: "Disconnect this source and keep its library snapshot?")
            );
        }
        var unit = origin.GameCount == 1 ? "game" : "games";
        var count = origin.LastSync is null ? "" : $" · {origin.GameCount} {unit}";
        return new(
            origin.Id,
            origin.Local
                ? origin.CurrentDevicePath ?? origin.Label
                : DisplayName(origin.Provider) + " · " + origin.Label,
            (origin.Local ? ScannerTitle(origin.Provider) + " · " : "") + origin.Description + count,
            actions,
            origin.Local ? FolderField : "person.crop.circle.fill",
            Connected: origin.Local ? null : origin.Connected
        );
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
        throw new NotSupportedException("Source settings expose their actions on each row.");

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    ) =>
        RunAsync(
            action,
            item,
            fields,
            _ => throw new InvalidOperationException("Open this operation in an interactive client."),
            token
        );

    public async Task<string> RunAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        Action<Uri> openBrowser,
        CancellationToken token
    )
    {
        var parts = action.Split('/', 2);
        switch (parts[0])
        {
            case "bind":
                var origin = await games.Bind(
                    parts[1],
                    new(() => fields["token"]),
                    new(_ => { }, url => openBrowser(new Uri(url))),
                    token
                );
                return "Connected " + origin.Label + ".";
            case "rescan":
                var folder = games.Connections().Single(o => o.Id.Equals(item, StringComparison.Ordinal));
                return await Scan(
                    folder.Provider,
                    folder.CurrentDevicePath
                        ?? throw new InvalidOperationException("This folder belongs to another device."),
                    token
                );
            case "scan":
                return await Scan(parts[1], fields[FolderField], token);
            case "sync":
                return $"Synchronized {await games.Sync(item, token)} games.";
            case "disconnect":
                games.Disconnect(item);
                return "Source disconnected.";
            default:
                throw new ArgumentException("Unknown source action.", nameof(action));
        }
    }

    private async Task<string> Scan(string scanner, string folder, CancellationToken token)
    {
        var result = await games.Scan(scanner, folder, token);
        return $"Recognized {result.Found} games."
            + (result.Unreadable.Count == 0 ? "" : " Skipped: " + string.Join(", ", result.Unreadable));
    }
}
