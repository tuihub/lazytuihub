namespace LazyTuiHub.Plugin.TuiHub.Games;

internal static class GamesRequests
{
    public sealed record AddGame(string Title);

    public sealed record ImportCatalog(string Provider, string SourceId, string? GameId = null);

    public sealed record BindConnection(string Provider, string? PersonalToken = null);

    public sealed record Scan(string Scanner, string Root);

    public sealed record LinkCatalog(string Provider, string SourceId);

    public sealed record PatchFields(
        string? Field = null,
        string? Value = null,
        Dictionary<string, string?>? Fields = null,
        string? Title = null,
        string[]? Categories = null
    );

    public sealed record AssignObservation(string Connection, string Evidence, string GameId);

    public sealed record SplitObservation(string Connection, string Evidence, string Title);

    public sealed record FollowLibraryNews(bool Refresh = true);
}
