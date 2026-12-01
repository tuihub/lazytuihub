using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class TypeScale
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery query)
    {
        var phrase = query.Filter("word") is { Length: > 0 } word ? word : "Aa · 字形 · 0123";
        return
        [
            Specimen.Show(
                "Text hierarchy",
                [
                    new UiGroup("Title", [new UiText(phrase, UiTextStyle.Title)]),
                    new UiGroup("Heading", [new UiText(phrase, UiTextStyle.Heading)]),
                    new UiGroup("Body", [new UiText(phrase)]),
                    new UiGroup("Caption", [new UiText(phrase, UiTextStyle.Caption)]),
                ],
                description: "Read the same phrase at each semantic size. Change its length or compare multilingual phrases to inspect wrapping.",
                controls: [new UiInput(new("word", "Sample text", Value: phrase), Live: true)]
            ),
            Specimen.Show(
                "Figures in a column",
                [new UiText("11:11:11", UiTextStyle.Number), new UiText("08:58:09", UiTextStyle.Number)]
            ),
        ];
    }
}
