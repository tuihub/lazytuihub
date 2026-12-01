using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class ArticleBlocks
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Byline and reading blocks",
                [
                    new UiArticle(
                        new(
                            "Article heading",
                            "",
                            Byline: new("Publication", new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero), true),
                            Blocks:
                            [
                                new("heading", [new("Section heading")]),
                                new(
                                    "paragraph",
                                    [new("A paragraph follows the reading column and wraps at the available measure.")]
                                ),
                                new("quote", [new("A quotation is inset from the body text.")]),
                                new("code", [new("var edition = 1;")]),
                                new("bullet", [new("A list item")]),
                                new("image", [new("Image caption")]),
                            ],
                            Link: "https://example.org/article"
                        )
                    ),
                ],
                description: "Compare the byline, body measure, quotation, code, image fallback and source link in the reader’s native typography."
            ),
        ];
}
