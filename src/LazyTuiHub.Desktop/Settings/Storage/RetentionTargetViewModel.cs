using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Settings.Storage;

public sealed partial class RetentionTargetViewModel : DesktopViewModel
{
    private readonly RetentionRecord record;
    private readonly PluginRuntime runtime;
    private readonly ResourceAccess access;
    private bool savedEnabled;

    public RetentionTargetViewModel(
        RetentionView target,
        PluginRuntime runtime,
        ResourceAccess access,
        RunDesktopOperation run
    )
        : base(run)
    {
        record = target.Saved;
        this.runtime = runtime;
        this.access = access;
        savedEnabled = isEnabled = record.Enabled;
        state = target.State;
        reason = target.Reason;
    }

    public string Owner => record.Owner;
    public string Table => record.Table.Name;
    public string Namespace => record.Table.Namespace;
    public string LastCleanup =>
        record.LastCleaned is { } time ? $"{time.ToLocalTime():g} · {record.LastDeleted} deleted" : "Not cleaned yet";

    [ObservableProperty]
    private string state;

    [ObservableProperty]
    private string? reason;

    [ObservableProperty]
    private bool isEnabled;

    partial void OnIsEnabledChanged(bool value)
    {
        if (value != savedEnabled)
            SaveCommand.Execute(value);
    }

    [RelayCommand]
    private Task SaveAsync(bool enabled) =>
        ExecuteTrackedAsync(_ =>
        {
            try
            {
                access.Require(ResourceUri.SystemControl("operations"), AccessMode.Write);
                runtime.Retention.SetEnabled(record.Owner, record.Table, enabled);
                savedEnabled = enabled;
                var current = runtime
                    .Retention.List()
                    .Single(item =>
                        string.Equals(item.Saved.Owner, record.Owner, StringComparison.Ordinal)
                        && item.Saved.Table == record.Table
                    );
                State = current.State;
                Reason = current.Reason;
            }
            catch
            {
                IsEnabled = savedEnabled;
                throw;
            }
            return Task.CompletedTask;
        });
}
