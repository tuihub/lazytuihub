using LazyTuiHub.Interaction;
using LazyTuiHub.Web;

namespace LazyTuiHub.Access;

internal sealed class WebSessionInspector(AccountAuthority authority) : IWebSessionInspector
{
    public bool AccessEnabled => true;

    public WorkspaceIdentity? Inspect(HttpContext context)
    {
        var token = AccessHosting.Token(context.Request);
        if (token is null)
            return null;
        return authority.Inspect(token, context.Request.Headers[AccessHosting.AccountHeader].FirstOrDefault());
    }
}
