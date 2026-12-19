using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web;

namespace LazyTuiHub.Access;

internal sealed class WebSessionInspector(AccountAuthority authority, TimeProvider clock) : IWebSessionInspector
{
    public bool AccessEnabled => authority.AccessEnabled;
    public ClientAuthDescriptor AuthDescriptor => authority.ClientAuthDescriptor;
    public string PermissionProviderId => authority.PermissionProviderId;

    public WorkspaceIdentity? Inspect(HttpContext context) =>
        TryResolveAuth(context) is { } auth ? authority.BuildIdentity(auth) : null;

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(HttpContext context) =>
        TryResolveAuth(context) is { } auth ? authority.ListAccessibleSpaces(auth) : [];

    private AuthenticatedContext? TryResolveAuth(HttpContext context)
    {
        if (
            context.Items.TryGetValue(AccessHosting.AuthenticatedContextKey, out var cached)
            && cached is AuthenticatedContext existing
        )
            return existing;
        try
        {
            return authority.AuthenticateEnvironment(AccessHosting.BuildEnvironment(context, clock));
        }
        catch (Exception error)
            when (error is LazyTuiHub.Framework.AccessRequiredException or LazyTuiHub.Framework.AccessDeniedException)
        {
            return null;
        }
    }
}
