using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;

namespace LazyTuiHub.Operations;

internal sealed class DaoOperations(PluginRuntime runtime)
{
    [Capability("Inspect workspace schema migrations and retention targets.")]
    public object List() =>
        new
        {
            CleanupNotice = RetentionRuntime.CleanupNotice,
            Migrations = runtime.Migrator.InspectTracks(),
            Retention = runtime.Retention.List(),
        };

    [Capability(
        "Clean expired records from explicitly registered retention collections.",
        DataLossNotice = RetentionRuntime.CleanupNotice
    )]
    public object Clean(CancellationToken token) => runtime.Retention.Clean(DateTimeOffset.UtcNow, token);

    [Capability("Pause retention for a collection.")]
    public object Pause(string owner, string collection) => SetRetention(owner, collection, false);

    [Capability("Resume retention for a collection.")]
    public object Resume(string owner, string collection) => SetRetention(owner, collection, true);

    private object SetRetention(string owner, string collection, bool enabled)
    {
        runtime.Retention.SetEnabled(owner, collection, enabled);
        return runtime.Retention.List();
    }
}
