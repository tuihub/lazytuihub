using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

public static class UniversalResources
{
    public static ResourceDictionary Create(UniversalDesign design)
    {
        var resources = new ResourceDictionary
        {
            ["UniversalReduceMotion"] = UniversalMotion.Reduced,
            ["UniversalPageTransition"] = new DesignPageTransition(),
            ["UniversalBodyFont"] = BodyFont(design),
            ["UniversalMonoFont"] = new FontFamily(
                "SF Mono, Cascadia Mono, JetBrains Mono, Menlo, Consolas, monospace"
            ),
        };
        Include(resources, $"Themes/Tokens/{design}.axaml");
        Include(resources, $"Themes/Icons/{design}.axaml");
        foreach (var size in new[] { "Xs", "Sm", "Md", "Lg", "Xl", "2Xl" })
            AddInset(resources, $"UniversalSpace{size}", $"UniversalInset{size}");
        AddInset(resources, "UniversalHairline", "UniversalHairlineThickness");
        return resources;
    }

    private static void AddInset(ResourceDictionary resources, string scalarKey, string insetKey)
    {
        resources.TryGetResource(scalarKey, null, out var value);
        resources[insetKey] = new Thickness((double)value!);
    }

    private static void Include(ResourceDictionary resources, string path)
    {
        var source = new Uri($"avares://LazyTuiHub.UniversalUi/{path}");
        resources.MergedDictionaries.Add(new ResourceInclude(source) { Source = source });
    }

    private static FontFamily BodyFont(UniversalDesign design) =>
        design switch
        {
            UniversalDesign.Fluent when OperatingSystem.IsWindows() => new FontFamily(
                "Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI, Microsoft YaHei, $Default"
            ),
            UniversalDesign.Fluent => new FontFamily(
                "Inter, PingFang SC, Microsoft YaHei UI, Noto Sans CJK SC, $Default"
            ),
            UniversalDesign.MacOS => new FontFamily(".AppleSystemUIFont, PingFang SC, Hiragino Sans GB, $Default"),
            UniversalDesign.Material => new FontFamily(
                "avares://LazyTuiHub.UniversalUi/Themes/Fonts#Roboto, PingFang SC, Microsoft YaHei UI, Noto Sans CJK SC, $Default"
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(design)),
        };
}
