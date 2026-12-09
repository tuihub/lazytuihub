using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Humanizer;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class ScanFolderDrawerViewModel : GameDrawerViewModel
{
    public ScanFolderDrawerViewModel(GamesWorkspaceContext context, string? scannerId = null, string? path = null)
        : base(context)
    {
        Scanners = context.Operations.InstallationScanners;
        selectedScanner = Scanners.FirstOrDefault(scanner =>
            scanner.Id.Equals(scannerId ?? "discover", StringComparison.Ordinal)
        ) ?? (Scanners.Count > 0 ? Scanners[0] : null);
        folderPath = path ?? string.Empty;
    }

    public IReadOnlyList<IInstallationScanner> Scanners { get; }
    public string ScannerDescription =>
        SelectedScanner?.Description ?? "Enable an installation scanner to discover local games.";
    public string CloseText => ScanCompleted ? "Done" : "Cancel";
    public bool HasSkippedPaths => SkippedPaths.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScannerDescription))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private IInstallationScanner? selectedScanner;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string folderPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CloseText))]
    private bool scanCompleted;

    [ObservableProperty]
    private string? scanNotice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSkippedPaths))]
    private IReadOnlyList<string> skippedPaths = [];

    private bool CanSubmit() => SelectedScanner is not null && !string.IsNullOrWhiteSpace(FolderPath);

    [RelayCommand]
    private Task BrowseAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async _ =>
            {
                var path = await Context.Platform.PickFolderAsync("Choose a game library");
                if (path is not null)
                    FolderPath = path;
            },
            token
        );

    [RelayCommand(CanExecute = nameof(CanSubmit), IncludeCancelCommand = true)]
    private Task SubmitAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async ct =>
            {
                ScanCompleted = false;
                ScanNotice = null;
                SkippedPaths = [];
                ScanSummary summary;
                try
                {
                    summary = await Context.Operations.Scan(SelectedScanner!.Id, FolderPath.Trim(), ct);
                }
                finally
                {
                    await Context.RefreshAsync(null);
                }
                SkippedPaths = summary.Unreadable;
                ScanNotice = "Found " + "installation".ToQuantity(summary.Found) + ".";
                ScanCompleted = true;
                Context.Toasts.Show(ScanNotice);
            },
            token
        );
}
