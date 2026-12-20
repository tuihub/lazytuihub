using LazyTuiHub.Access;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Operations;

internal sealed class ResourceOperations(PluginRuntime plugins, ResourceAccess access, IServiceProvider services)
{
    [Capability(
        "Inspect a LazyTuiHub resource URI using cold-path reflection, effective grants, and deep-link routing."
    )]
    public ResourceDebugInspection Inspect(string uri)
    {
        access.Require(AccountAuthority.OperationsUri, AccessMode.Write);
        return ResourceDebugInspector.Inspect(uri, plugins, access, services);
    }
}
