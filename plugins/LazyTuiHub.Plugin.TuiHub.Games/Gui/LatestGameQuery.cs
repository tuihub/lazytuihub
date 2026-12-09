namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

// Each UI target accepts results and errors only from its most recent read.
internal sealed class LatestGameQuery
{
    private int revision;

    public void Invalidate() => revision++;

    public async Task<T?> ReadAsync<T>(Task<T> query)
        where T : class
    {
        var request = ++revision;
        try
        {
            var result = await query;
            return request == revision ? result : null;
        }
        catch (Exception) when (request != revision)
        {
            return null;
        }
    }
}
