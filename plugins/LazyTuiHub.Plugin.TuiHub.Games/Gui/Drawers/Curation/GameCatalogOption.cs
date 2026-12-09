namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GameCatalogOption(string Id)
{
    public string Name => LibraryText.Name(Id);
}
