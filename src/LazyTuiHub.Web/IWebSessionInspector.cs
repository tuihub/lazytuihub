using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web;

public interface IWebSessionInspector
{
    bool AccessEnabled { get; }
    ClientAuthDescriptor AuthDescriptor { get; }
    string PermissionProviderId { get; }
    WorkspaceIdentity? Inspect(HttpContext context);
    IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(HttpContext context);
}
