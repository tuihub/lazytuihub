namespace LazyTuiHub.Sdk;

public interface IPostgreSqlPluginStorage : IPluginStorage
{
    string ConnectionString { get; }
    string Schema { get; }
}
