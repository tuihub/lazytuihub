using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Posters
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery query)
    {
        return
        [
            Specimen.Show(
                "Artwork, placeholders and long titles",
                [
                    new UiGroup(
                        "",
                        Items().Select(i => (UiComponent)new UiPoster(i, query.Filter("alias"))).ToArray(),
                        UiArrangement.Grid
                    ),
                ],
                Resizable: true,
                description: "Compare title baselines across covers and missing artwork. Enter “小镇” to highlight an alias match.",
                controls: [new UiInput(new("alias", "Match alias", Value: query.Filter("alias")), Live: true)]
            ),
            Specimen.Show(
                "Grid and table",
                [new UiWorkspacePane("posters", "Media shelf")],
                controls: [new UiWindowLink("Open media shelf", "posters")],
                description: "Switch between Grid and Table to compare artwork with the sortable collection."
            ),
        ];
    }

    public static UiItem[] Items()
    {
        const int observatoryMinutes = 85;
        const int harborMinutes = 240;
        const string cover =
            """<svg xmlns="http://www.w3.org/2000/svg" width="240" height="360"><rect width="240" height="360" fill="#183653"/><circle cx="165" cy="89" r="42" fill="#f9db92"/><path d="M0 280 96 105 142 205 183 152 240 255V360H0" fill="#527c88"/></svg>""";
        var image = "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(cover));
        return
        [
            new(
                "observatory",
                "Northern Observatory",
                "Installed",
                Shelf: new(image, "Local collection", observatoryMinutes, null, null)
            ),
            new(
                "night",
                "Night Train",
                "Needs match",
                Shelf: new(null, "Folder", null, null, null, Detection: "Godot", NeedsMatch: true)
            ),
            new(
                "harbor",
                "The Long Voyage into Glass Harbor",
                "Online library",
                Shelf: new(null, "Online account", harborMinutes, null, null)
            ),
            new(
                "atlas",
                "An Atlas of the Last Observatory at the Edge of the Northern Sea · 北方紀行",
                "Installed",
                Shelf: new(image, "Local collection", null, null, null)
            ),
            new(
                "town",
                "Town by the Sea",
                "Online library",
                Shelf: new(null, "Imported", null, null, null, Aliases: ["小镇"])
            ),
        ];
    }

    public static IWorkspacePage Open()
    {
        return Library.Open();
    }
}
