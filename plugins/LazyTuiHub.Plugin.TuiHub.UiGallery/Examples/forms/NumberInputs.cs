using System.Globalization;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class NumberInputs
{
    private const int Maximum = 10;

    public static IReadOnlyList<UiComponentSection> Slider(UiQuery query) =>
        [
            Specimen.Show(
                "Drag to set the level",
                [new UiNumberInput("amount", "Level", Current(query), 0, Maximum)],
                description: "Drag the thumb or use the arrow keys to adjust the level."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Stepper(UiQuery query) =>
        [
            Specimen.Show(
                "Change a count",
                [new UiNumberInput("amount", "Copies", Current(query), 0, Maximum, Stepper: true)],
                description: "Increment or decrement the count. Each step changes it by one."
            ),
        ];

    private static double Current(UiQuery query) =>
        double.TryParse(query.Filter("amount"), NumberStyles.Float, CultureInfo.InvariantCulture, out var current)
            ? current
            : 0;
}
