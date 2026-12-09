using System.Globalization;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.UniversalUi.Gallery.Catalog;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;

namespace LazyTuiHub.UniversalUi.Gallery.Navigation;

internal sealed partial class GalleryViewModel : ObservableObject, IDisposable
{
    private readonly Action<ThemeVariant> setTheme;
    private readonly Action<bool> setMotion;
    public IReadOnlyList<GalleryEntry> Entries { get; }
    public ThemeChoice[] Themes { get; } =
    [
        new("Light 明亮", ThemeVariant.Light),
        new("Dark 深色", ThemeVariant.Dark),
        new("System 系统", ThemeVariant.Default),
    ];
    public string DesignLabel { get; }

    [ObservableProperty]
    private GalleryEntry? selectedEntry;

    [ObservableProperty]
    private ThemeChoice theme;

    [ObservableProperty]
    private bool reducedMotion;

    [ObservableProperty]
    private double windowWidth;

    [ObservableProperty]
    private bool isPaneOpen;

    internal GalleryViewModel(GalleryOptions options, Action<ThemeVariant> setTheme, Action<bool> setMotion)
    {
        this.setTheme = setTheme;
        this.setMotion = setMotion;
        theme = Themes.First(choice => choice.Variant == options.Theme);
        reducedMotion = options.ReducedMotion;
        windowWidth = options.Width;
        DesignLabel = "Universal UI · " + UniversalStyles.ResolveDesign(options.Design) + " · 冷启动 / cold start";
        var components = GalleryCatalog.CreateEntries();
        var entries = new List<GalleryEntry>();
        foreach (var group in components.GroupBy(entry => entry.Group, StringComparer.Ordinal))
        {
            entries.Add(
                new(
                    "category-" + group.First().Id,
                    group.Key,
                    group.Key,
                    "组件目录 / Component catalogue",
                    UniversalSymbol.Folder,
                    new CategorySample(group.ToArray(), NavigateCommand),
                    "",
                    "",
                    true
                )
            );
            entries.AddRange(group);
        }
        Entries = entries;
        SelectedEntry = options.Component is null
            ? Entries[0]
            : components.FirstOrDefault(entry => string.Equals(entry.Id, options.Component, StringComparison.Ordinal))
                ?? throw new ArgumentException("Unknown component: " + options.Component, nameof(options));
    }

    public void Dispose()
    {
        foreach (var toast in Entries.Select(entry => entry.Sample).OfType<ToastHostSample>())
            toast.Dispose();
    }

    partial void OnThemeChanged(ThemeChoice value) => setTheme(value.Variant);

    partial void OnReducedMotionChanged(bool value) => setMotion(value);

    [RelayCommand]
    private void Navigate(GalleryEntry entry)
    {
        SelectedEntry = entry;
        IsPaneOpen = false;
    }

    [RelayCommand]
    private void SetWidth(string value) => WindowWidth = double.Parse(value, CultureInfo.InvariantCulture);
}
