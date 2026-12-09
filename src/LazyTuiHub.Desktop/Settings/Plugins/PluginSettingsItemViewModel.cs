using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Settings.Plugins;

public sealed partial class PluginSettingsItemViewModel : DesktopViewModel
{
    private readonly PluginOperations plugins;
    private readonly Action changed;
    private readonly bool initiallyEnabled;
    private bool savedEnabled;

    public PluginSettingsItemViewModel(
        PluginView plugin,
        PluginOperations plugins,
        RunDesktopOperation run,
        Action changed
    )
        : base(run)
    {
        this.plugins = plugins;
        this.changed = changed;
        Id = plugin.Saved.Spec.Id;
        Name = plugin.Saved.Spec.Name;
        Required = plugin.Saved.Spec.Required;
        initiallyEnabled = savedEnabled = isEnabled = plugin.Saved.Enabled;
        Activation = plugin.Activation;
        Availability = plugin.Availability;
        Reason = plugin.Reason;
        DeclaredPages = string.Join(", ", plugin.Saved.Declaration.Pages.Select(page => page.Title));
    }

    public string Id { get; }
    public string Name { get; }
    public bool Required { get; }
    public string Activation { get; }
    public string Availability { get; }
    public string? Reason { get; }
    public string DeclaredPages { get; }
    public bool CanToggle => !Required;
    public bool RequiresRestart => savedEnabled != initiallyEnabled;
    public string AfterRestart => IsEnabled ? "Enabled" : "Disabled";
    public string Summary =>
        (Required, RequiresRestart) switch
        {
            (true, _) => $"{Activation} · Required",
            (_, true) => $"{AfterRestart} after restart",
            _ => Activation,
        };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AfterRestart))]
    private bool isEnabled;

    partial void OnIsEnabledChanged(bool value)
    {
        if (value != savedEnabled)
            SaveCommand.Execute(value);
    }

    internal void Refresh(PluginView plugin)
    {
        savedEnabled = plugin.Saved.Enabled;
        IsEnabled = savedEnabled;
        OnPropertyChanged(nameof(AfterRestart));
        OnPropertyChanged(nameof(RequiresRestart));
        OnPropertyChanged(nameof(Summary));
    }

    [RelayCommand]
    private Task SaveAsync(bool enabled) =>
        ExecuteTrackedAsync(_ =>
        {
            try
            {
                plugins.SetEnabled(Id, enabled);
                savedEnabled = enabled;
                OnPropertyChanged(nameof(RequiresRestart));
                OnPropertyChanged(nameof(Summary));
                changed();
            }
            catch
            {
                IsEnabled = savedEnabled;
                OnPropertyChanged(nameof(AfterRestart));
                throw;
            }
            return Task.CompletedTask;
        });
}
