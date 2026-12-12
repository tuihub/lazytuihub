namespace LazyTuiHub.Web;

public interface IWebEventBroadcaster
{
    void Publish(string pluginId, string type, object? payload = null);
}
