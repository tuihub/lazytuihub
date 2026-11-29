namespace LazyTuiHub.Plugin.TuiHub.Games;

public interface IGameNewsProvider
{
    string Id { get; }
    bool Available { get; }
    Task<string> FollowAsync(string sourceId, string title, bool refresh, CancellationToken token);
}
