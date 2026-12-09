using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using AvaloniaUniversal.Consumers;
using AvaloniaUniversal.Host.Designs;
using AvaloniaUniversal.Sample;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host;

internal sealed class ExperimentWindow : Window
{
    private readonly SearchPage search = new();
    private readonly ExportPreset preset = new();
    private readonly ContentControl viewport = new();
    private readonly ComboBox designChoice;
    private readonly ComboBox modeChoice;
    private readonly ComboBox pageChoice;
    private DesignPresentation design;
    internal PageModel SearchModel => (PageModel)search.Model;
    internal IPrototypePage CurrentPage => pageChoice.SelectedIndex == 0 ? search : preset;

    internal ExperimentWindow(string designName, bool semantic)
    {
        design = Designs(designName);
        ((ProbeApp)Application.Current!).SetDesign(design);
        Title =
            $"Avalonia comparison · host {HostInteraction.Name}{(HostInteraction.IsSimulated ? " (simulated aliases)" : "")}";
        Width = 1040;
        Height = 850;
        MinWidth = 360;
        MinHeight = 480;
        designChoice = new ComboBox
        {
            Name = "DesignChoice",
            MinWidth = 140,
            ItemsSource = new[] { "fluent", "material", "macos" },
            SelectedIndex = Array.IndexOf(new[] { "fluent", "material", "macos" }, designName),
        };
        modeChoice = new ComboBox
        {
            Name = "CompositionChoice",
            MinWidth = 230,
            ItemsSource = new[] { "A · direct controls", "B · semantic composition" },
            SelectedIndex = semantic ? 1 : 0,
        };
        pageChoice = new ComboBox
        {
            Name = "PageChoice",
            MinWidth = 190,
            ItemsSource = new[] { "Collection browser", "Export preset" },
            SelectedIndex = 0,
        };
        AutomationProperties.SetName(designChoice, "Design system");
        AutomationProperties.SetName(modeChoice, "Composition approach");
        AutomationProperties.SetName(pageChoice, "Sample page");
        var back = new Button { Name = "BackToCollection", Content = "Back to collection" };
        back.Click += (_, _) => pageChoice.SelectedIndex = 0;
        var top = new WrapPanel
        {
            Margin = new Thickness(16),
            ItemSpacing = 12,
            LineSpacing = 8,
            Children = { designChoice, modeChoice, pageChoice, back },
        };
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { top, viewport } };
        Grid.SetRow(viewport, 1);
        Content = root;
        designChoice.SelectionChanged += (_, _) =>
        {
            viewport.Content = null;
            design = Designs((string)designChoice.SelectedItem);
            ((ProbeApp)Application.Current!).SetDesign(design);
            Recompose();
        };
        modeChoice.SelectionChanged += (_, _) => Recompose();
        pageChoice.SelectionChanged += (_, _) => Recompose();
        Recompose();
    }

    private void Recompose()
    {
        viewport.Content = null;
        viewport.Content = new FixtureRenderer(design, modeChoice.SelectedIndex == 1, this).Create(
            CurrentPage.Build(),
            CurrentPage.Model
        );
    }

    internal void SwitchDesign(string name) => designChoice.SelectedItem = name;

    internal void ShowPreset() => pageChoice.SelectedIndex = 1;

    internal void ReturnToCollection() => pageChoice.SelectedIndex = 0;

    internal static DesignPresentation Designs(string name) =>
        name switch
        {
            "fluent" => new FluentDesign(),
            "material" => new MaterialDesign(),
            "macos" => new MacDesign(),
            _ => throw new ArgumentException("Choose fluent, material or macos.", nameof(name)),
        };
}
