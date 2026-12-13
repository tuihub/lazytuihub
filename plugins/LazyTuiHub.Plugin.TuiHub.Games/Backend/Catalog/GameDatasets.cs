namespace LazyTuiHub.Plugin.TuiHub.Games;

internal static class GameDatasets
{
    public static Stream OpenIdList() => Open("game_id_list.json");

    private static Stream Open(string name) =>
        typeof(GameDatasets).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidOperationException($"Missing embedded Games dataset: {name}");
}
