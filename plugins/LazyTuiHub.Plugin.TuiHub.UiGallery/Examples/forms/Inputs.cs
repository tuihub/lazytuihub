using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Inputs
{
    public static IReadOnlyList<UiComponentSection> Fields(UiQuery query) =>
        [
            .. Text(query),
            .. Password(query),
            .. Validation(query),
            Specimen.Show("Disabled", [new UiInput(new("locked", "Reference", Value: "Read only"), Enabled: false)]),
        ];

    public static IReadOnlyList<UiComponentSection> Text(UiQuery query) =>
        [
            Specimen.Show(
                "Commit on Return",
                [
                    new UiInput(new("title", "Label", Value: query.Filter("title"))),
                    new UiText("Submitted: " + query.Filter("title"), UiTextStyle.Caption),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Search(UiQuery query)
    {
        var term = query.Filter("term");
        string[] options = ["Alpha", "Beta", "Gamma"];
        var matches = options.Where(o => o.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
        return
        [
            Specimen.Show(
                "Filter as you type",
                [
                    new UiInput(new("term", "Search items", Value: term, Kind: "search"), Live: true),
                    new UiText(matches.Length == 0 ? "No matches" : string.Join(", ", matches)),
                ],
                description: "Type a name, then clear the search to restore all items."
            ),
        ];
    }

    public static IReadOnlyList<UiComponentSection> Password(UiQuery _) =>
        [
            Specimen.Show(
                "Masked characters",
                [new UiInput(new("secret", "Sample password", Secret: true))],
                description: "Type a sample value to inspect masking."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Multiline(UiQuery query) =>
        [
            Specimen.Show(
                "Edit across line breaks",
                [
                    new UiInput(
                        new(
                            "notes",
                            "Text",
                            Value: query.Filters.GetValueOrDefault("notes", "A first line.\nA second line of text."),
                            Kind: "multiline"
                        ),
                        Live: true
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Tags(UiQuery query) =>
        [
            Specimen.Show(
                "Add and remove tokens",
                [
                    new UiInput(
                        new(
                            "terms",
                            "Tags",
                            Value: query.Filters.GetValueOrDefault("terms", "Draft, Reviewed, Published"),
                            Kind: "tags"
                        ),
                        Live: true
                    ),
                ],
                description: "Add a tag with Return. Activate a chip to remove it."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Validation(UiQuery query)
    {
        var address = query.Filter("address");
        bool valid = Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
        return
        [
            Specimen.Show(
                "Validate a URL",
                [
                    new UiInput(
                        new("address", "URL", Value: address),
                        valid ? null : "Enter an HTTP or HTTPS address.",
                        Live: true
                    ),
                ],
                description: "Correct the URL to clear its error."
            ),
        ];
    }
}
