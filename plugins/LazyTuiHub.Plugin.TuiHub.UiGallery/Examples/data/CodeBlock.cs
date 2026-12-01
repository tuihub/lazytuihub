using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class CodeBlock
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _)
    {
        return [Specimen.Show("Source", [new UiCode("new UiText(\"Section title\", UiTextStyle.Title)")])];
    }
}
