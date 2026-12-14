namespace LazyTuiHub.Plugin.TuiHub.Games;

public interface IGameReferenceLookup
{
    (string Id, string Title)? FindBySource(string provider, string externalId);
}
