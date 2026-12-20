using System.Data.Common;

namespace LazyTuiHub.Sdk;

public interface IPostgreSqlStorageHelper
{
    DbConnection OpenConnection(IPostgreSqlPluginStorage storage);
    string Qualify(IPostgreSqlPluginStorage storage, string objectName);
}
