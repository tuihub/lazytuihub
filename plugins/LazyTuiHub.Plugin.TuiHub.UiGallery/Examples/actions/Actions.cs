using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Actions
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery query)
    {
        bool available = query.Filter("state") is not "disabled";
        bool longLabels = query.Filter("labels") is "long";
        return
        [
            Specimen.Show(
                "Action priority and overflow",
                [
                    new UiActionGroup(
                        new("edit", longLabels ? "Edit selected items" : "Edit"),
                        new("duplicate", longLabels ? "Duplicate selected items" : "Duplicate", Enabled: available),
                        [new("refresh", "Refresh"), new("export", "Export")]
                    ),
                ],
                Resizable: true,
                description: "Narrow the group until Duplicate moves into More. Disable Duplicate, then open More to check its position and availability.",
                controls:
                [
                    new UiPicker(
                        new(
                            "labels",
                            "Labels",
                            Value: longLabels ? "long" : "short",
                            Choices: [new("short", "Short"), new("long", "Long")]
                        )
                    ),
                    new UiPicker(
                        new(
                            "state",
                            "Duplicate",
                            Value: available ? "enabled" : "disabled",
                            Choices: [new("enabled", "Enabled"), new("disabled", "Disabled")]
                        )
                    ),
                ]
            ),
            Specimen.Show(
                "Command combinations",
                [
                    new UiGroup("Primary only", [new UiActionGroup(new("edit", "Edit"), null, [])]),
                    new UiGroup(
                        "Frequent action",
                        [new UiActionGroup(new("edit", "Edit"), new("match", "Duplicate"), [])]
                    ),
                    new UiGroup(
                        "Menu actions",
                        [new UiActionGroup(new("edit", "Edit"), null, [new("refresh", "Refresh")])]
                    ),
                ],
                Horizontal: true
            ),
        ];
    }
}
