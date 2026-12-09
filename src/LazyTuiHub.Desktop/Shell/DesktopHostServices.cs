using Avalonia.Controls;
using Avalonia.Threading;
using LazyTuiHub.Desktop.Settings.Developer;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Desktop;

public sealed class DesktopHostServices(Window owner)
    : IDesktopNavigationService,
        IDesktopConfirmationService,
        IDesktopWorkspaceNotifications
{
    public DesktopPlatformService Platform { get; } = new(owner);
    public ToastService Toasts { get; } = new();
    internal Func<string, Task<bool>>? Navigate { get; set; }
    internal Func<IReadOnlySet<string>, Task>? Refresh { get; set; }
    private OperationsPaletteWindow? operationsWindow;

    internal void CloseOperations() => operationsWindow?.Close();

    internal async Task ShowOperationsAsync(OperationsRunnerViewModel model)
    {
        if (operationsWindow is not null)
        {
            operationsWindow.Activate();
            return;
        }
        operationsWindow = new() { DataContext = model };
        _ = new OperationsPaletteLifetime(operationsWindow, model);
        try
        {
            await operationsWindow.ShowDialog(owner);
        }
        finally
        {
            operationsWindow = null;
        }
    }

    public void Configure(IServiceCollection services)
    {
        services.AddSingleton<IDesktopPlatformService>(Platform);
        services.AddSingleton<IDesktopConfirmationService>(this);
        services.AddSingleton<IDesktopNavigationService>(this);
        services.AddSingleton<IDesktopWorkspaceNotifications>(this);
        services.AddSingleton<IToastService>(Toasts);
        services.AddSingleton<DesktopWorkspaceViews>();
    }

    public async Task NotifyChangedAsync(IReadOnlySet<string> changedGroups) =>
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Refresh is null)
                return;
            try
            {
                await Refresh(changedGroups);
            }
            catch (Exception error)
            {
                Toasts.Show(
                    "Workspace data changed, but a view could not refresh: " + error.GetBaseException().Message,
                    ToastSeverity.Warning
                );
            }
        });

    public async Task<bool> NavigateAsync(string moduleId) =>
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Navigate is not null && await Navigate(moduleId))
                return true;
            Toasts.Show("This module is unavailable in the current workspace.", ToastSeverity.Warning);
            return false;
        });

    public async Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText = "Continue",
        bool destructive = false,
        CancellationToken cancellationToken = default
    ) =>
        await Dispatcher.UIThread.InvokeAsync(() =>
            new Confirmation(title, message)
            {
                ConfirmText = confirmText,
                Role = destructive ? ActionRole.Destructive : ActionRole.Normal,
            }.ShowAsync(owner, cancellationToken)
        );
}
