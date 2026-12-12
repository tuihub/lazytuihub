namespace LazyTuiHub.Sdk;

public interface IWebEventBroadcaster
{
    void Publish(string pluginId, string type, object? payload = null);
}
