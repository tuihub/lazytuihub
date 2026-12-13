using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed class RetentionRuntime : IRetentionCleanup
{
    public const string CleanupNotice =
        "Expired records in collections registered for retention will be permanently deleted.";

    private readonly RetentionCatalog catalog;
    private readonly SqliteKvStore kv;

    internal RetentionRuntime(SqliteDatabase database)
    {
        catalog = new(database);
        kv = new(database);
    }

    internal void Observe(PluginRegistration registration)
    {
        foreach (var collection in registration.Retentions)
            catalog.Observe(registration.Id, collection);
    }

    public IReadOnlyList<RetentionView> List() => catalog.Read().Select(Describe).ToArray();

    private static RetentionView Describe(RetentionRecord record)
    {
        if (!record.Enabled)
            return new(record, "paused", null);
        return new(record, record.LastError is null ? "ready" : "failed", record.LastError);
    }

    public void SetEnabled(string owner, string collection, bool enabled) =>
        catalog.SetEnabled(owner, collection, enabled);

    void IRetentionCleanup.Clean(DateTimeOffset now, CancellationToken token) => Clean(now, token);

    public IReadOnlyList<RetentionView> Clean(DateTimeOffset now, CancellationToken token = default)
    {
        foreach (var record in catalog.Read())
        {
            token.ThrowIfCancellationRequested();
            if (!record.Enabled)
                continue;
            int deleted;
            try
            {
                deleted = kv.DeleteExpired(record.Owner, record.Collection, now);
            }
            catch (Exception error)
            {
                catalog.Result(record, now, 0, error.Message);
                continue;
            }
            catalog.Result(record, now, deleted, null);
        }
        return List();
    }
}
