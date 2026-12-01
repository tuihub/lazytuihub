using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Progress
{
    public static IReadOnlyList<UiComponentSection> Both(UiQuery query) =>
        [.. Build(query), .. StatusExamples.Loading(query)];

    public static IReadOnlyList<UiComponentSection> Build(UiQuery query)
    {
        const double partial = 0.45;
        var state = query.Filter("amount");
        return
        [
            Specimen.Show(
                "A job from start to finish",
                [
                    new UiProgress(
                        "Processing",
                        state switch
                        {
                            "complete" => 1,
                            "running" => partial,
                            _ => 0,
                        }
                    ),
                ],
                controls:
                [
                    new UiPicker(
                        new(
                            "amount",
                            "Job state",
                            Value: state.Length == 0 ? "ready" : state,
                            Choices: [new("ready", "Ready"), new("running", "Running"), new("complete", "Complete")]
                        )
                    ),
                ]
            ),
        ];
    }
}
