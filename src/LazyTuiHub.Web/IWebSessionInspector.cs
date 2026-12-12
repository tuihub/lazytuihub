using LazyTuiHub.Interaction;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web;

public interface IWebSessionInspector
{
    bool AccessEnabled { get; }
    WorkspaceIdentity? Inspect(HttpContext context);
}
