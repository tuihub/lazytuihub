using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop.Settings.Storage;

public sealed partial class StorageRetentionViewModel : DesktopViewModel, IWorkspaceViewModel
{
    private readonly PluginRuntime runtime;
    private readonly ResourceAccess access;
    private readonly RunDesktopOperation run;
    private readonly IDesktopConfirmationService confirmation;
    private readonly IToastService toasts;

    public StorageRetentionViewModel(
        PluginRuntime runtime,
        ResourceAccess access,
        RunDesktopOperation run,
        IDesktopConfirmationService confirmation,
        IToastService toasts
    )
        : base(run)
    {
        this.runtime = runtime;
        this.access = access;
        this.run = run;
        this.confirmation = confirmation;
        this.toasts = toasts;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProviders))]
    private IReadOnlyList<StorageStatusItem> providers = [];

    [ObservableProperty]
    private IReadOnlyList<StorageStatusItem> requirements = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTargets))]
    private IReadOnlyList<RetentionTargetViewModel> targets = [];

    [ObservableProperty]
    private string? cleanupResult;

    public bool HasTargets => Targets.Count > 0;
    public bool HasProviders => Providers.Count > 0;

    public Task InitializeAsync() => RefreshCommand.ExecuteAsync(null);

    private void Reload()
    {
        access.Require(ResourceUri.SystemControl("operations"), AccessMode.Write);
        Providers = runtime
            .Daos.List()
            .Select(item => new StorageStatusItem(
                item.Capability.Backend,
                $"{item.Provider} · {item.Capability.Mode} / {item.Capability.Contract} · {item.Capability.Instance}"
            ))
            .ToArray();
        Requirements = runtime
            .List()
            .SelectMany(plugin =>
                plugin.Saved.Declaration.DaoRequirements.Select(requirement => new StorageStatusItem(
                    $"{plugin.Saved.Spec.Name} · {requirement.Name}",
                    runtime.Daos.Problem(requirement) ?? $"Ready · {requirement.Mode} / {requirement.Contract}"
                ))
            )
            .ToArray();
        Targets = runtime
            .Retention.List()
            .Select(target => new RetentionTargetViewModel(target, runtime, access, run))
            .ToArray();
    }

    [RelayCommand]
    private Task CleanAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            if (
                !await confirmation.ConfirmAsync(
                    "Clean expired records",
                    RetentionRuntime.CleanupNotice,
                    "Clean expired records",
                    destructive: true,
                    cancellationToken: token
                )
            )
                return;
            access.Require(ResourceUri.SystemControl("operations"), AccessMode.Write);
            var time = DateTimeOffset.UtcNow;
            var result = await Task.Run(() => runtime.Retention.Clean(time, token), token);
            var cleaned = result.Where(item => item.Saved.LastCleaned == time).ToArray();
            var failed = cleaned.Count(item => item.Saved.LastError is not null);
            CleanupResult =
                $"{cleaned.Sum(item => item.Saved.LastDeleted)} expired records deleted · {cleaned.Length} tables visited"
                + (failed > 0 ? $" · {failed} tables failed; inspect the retention targets below." : ".");
            Reload();
            toasts.Show(CleanupResult, failed > 0 ? ToastSeverity.Warning : ToastSeverity.Success);
        });

    [RelayCommand]
    private Task RefreshAsync() =>
        ExecuteTrackedAsync(_ =>
        {
            Reload();
            return Task.CompletedTask;
        });

    public Task RefreshAsync(IReadOnlySet<string> changedGroups) =>
        changedGroups.Contains("dao") || changedGroups.Contains("plugins")
            ? RefreshCommand.ExecuteAsync(null)
            : Task.CompletedTask;
}
