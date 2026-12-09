using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Data;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Consumers;

public sealed class ExportPreset : IPrototypePage, INotifyPropertyChanged
{
    private readonly ApplyCommand apply;
    private string presetName = "Reading notes";
    private bool includeMetadata = true;
    private string status = "Edit this export preset, then apply it.";

    public ExportPreset() => apply = new(this);

    public object Model => this;
    public event PropertyChangedEventHandler? PropertyChanged;

    public string PresetName
    {
        get => presetName;
        set
        {
            if (Set(ref presetName, value))
                apply.Changed();
        }
    }

    public bool IncludeMetadata
    {
        get => includeMetadata;
        set => Set(ref includeMetadata, value);
    }

    public string Status => status;
    public ExportOptions? Applied { get; private set; }

    public UiPage Build() =>
        new(
            "export-preset",
            "Export preset",
            [
                new UiText("status", new Binding(nameof(Status)), TextMeaning.Status),
                new UiGroup(
                    "definition",
                    "Preset details",
                    [
                        new UiField("name", "Preset name", TwoWay(nameof(PresetName)), Submit: apply),
                        new UiToggle("metadata", "Include source metadata", TwoWay(nameof(IncludeMetadata))),
                    ]
                ),
                new UiActions("apply", [new UiAction("apply-preset", "Apply preset", apply)]),
            ]
        );

    private static Binding TwoWay(string property) =>
        new(property) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged };

    private void Apply()
    {
        Applied = new(PresetName.Trim(), IncludeMetadata);
        status = $"Applied “{Applied.Name}” · metadata {(Applied.MetadataIncluded ? "included" : "omitted")}.";
        Notify(nameof(Applied));
        Notify(nameof(Status));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Notify(property);
        return true;
    }

    private void Notify(string? property) => PropertyChanged?.Invoke(this, new(property));

    public sealed record ExportOptions(string Name, bool MetadataIncluded);

    private sealed class ApplyCommand(ExportPreset page) : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => !string.IsNullOrWhiteSpace(page.PresetName);

        public void Execute(object? parameter)
        {
            if (CanExecute(parameter))
                page.Apply();
        }

        public void Changed() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
