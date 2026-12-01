using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class SourceField
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery query)
    {
        const string upstream = "Northern Observatory";
        var personal = query.Filters.GetValueOrDefault("override") ?? "北方天文台 · Personal edition";
        return
        [
            Specimen.Show(
                "Following, overridden and missing",
                [
                    new UiGroup(
                        "Following source",
                        [new UiInput(new("following", "Title", SourceValue: upstream, SourceLabel: "Catalog"))]
                    ),
                    new UiGroup(
                        "Personal override",
                        [
                            new UiInput(
                                new("override", "Title", Value: personal, SourceValue: upstream, SourceLabel: "Catalog")
                            ),
                        ]
                    ),
                    new UiGroup(
                        "Required value",
                        [
                            new UiInput(
                                new("required", "Title", Value: query.Filter("required")),
                                query.Filter("required").Length == 0 ? "Enter a title." : null
                            ),
                        ]
                    ),
                ],
                description: "Compare provenance at rest. Restore the personal title to the catalog value, then enter a title in the empty field."
            ),
            Specimen.Show(
                "Catalog confidence",
                [
                    new UiRecordCard(
                        new("confirmed", "Confirmed match", "Two catalog sources agree", Status: "confirmed")
                    ),
                    new UiRecordCard(new("possible", "Possible match", "Review the candidate", Status: "possible")),
                ]
            ),
        ];
    }
}
