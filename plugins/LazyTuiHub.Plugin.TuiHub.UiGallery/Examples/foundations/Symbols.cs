using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Symbols
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Semantic icon vocabulary",
                [
                    new UiGroup(
                        "",
                        new[]
                        {
                            UiSymbols.Add,
                            UiSymbols.Folder,
                            UiSymbols.Online,
                            UiSymbols.Available,
                            UiSymbols.Attention,
                            UiSymbols.Unknown,
                            UiSymbols.Download,
                            UiSymbols.Book,
                            UiSymbols.Games,
                            UiSymbols.Grid,
                            UiSymbols.Search,
                            UiSymbols.Workflow,
                            UiSymbols.Plugin,
                            UiSymbols.Account,
                        }
                            .Select(symbol => new UiText(symbol["ActionIcon".Length..], Symbol: symbol))
                            .ToArray(),
                        UiArrangement.Wrap
                    ),
                ]
            ),
        ];
}
