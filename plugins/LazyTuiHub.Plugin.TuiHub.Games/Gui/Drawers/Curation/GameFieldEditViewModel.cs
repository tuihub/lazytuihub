using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameFieldEditViewModel : ObservableObject
{
    private readonly string initialValue;
    private readonly string sourceValue;
    private readonly string sourceLabel;
    private readonly bool personal;

    public GameFieldEditViewModel(string name, GameField? effective, GameField? upstream, bool personal)
    {
        Name = name;
        initialValue = effective?.Value ?? string.Empty;
        sourceValue = upstream?.Value ?? string.Empty;
        sourceLabel = GameNames.FormatSource(upstream?.Source);
        this.personal = personal;
        value = initialValue;
    }

    public string Name { get; }
    public string Label => Name is GameField.Cover ? "Cover URL" : Name;
    public bool Multiline => Name is GameField.Description;
    public bool Changed => RestoreSource ? personal : !string.Equals(Value, initialValue, StringComparison.Ordinal);
    public bool CanReset => !RestoreSource && (personal || Changed);
    public bool IsEdited => !RestoreSource && (personal || Changed);
    public string Source => IsEdited ? "Edited" : sourceLabel;
    public string? Override => RestoreSource ? null : Value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Changed), nameof(CanReset), nameof(IsEdited), nameof(Source), nameof(Override))]
    private string value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Changed), nameof(CanReset), nameof(IsEdited), nameof(Source), nameof(Override))]
    private bool restoreSource;

    partial void OnValueChanged(string value) => RestoreSource = false;

    [RelayCommand]
    private void Reset()
    {
        Value = sourceValue;
        RestoreSource = true;
    }
}
