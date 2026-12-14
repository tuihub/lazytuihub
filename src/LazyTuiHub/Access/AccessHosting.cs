using System.Net.Http.Headers;
using LazyTuiHub.Framework;
using LazyTuiHub.Web.Hosting;

namespace LazyTuiHub.Access;

internal static class AccessHosting
{
    internal const string AccountHeader = "X-LazyTuiHub-Account";

    public static void Map(WebApplication app, IEndpointRouteBuilder api)
    {
        var authority = app.Services.GetRequiredService<AccountAuthority>();
        var access = app.Services.GetRequiredService<ResourceAccess>();
        var mediaTickets = app.Services.GetRequiredService<MediaTicketService>();
        app.Use(
            async (context, next) =>
            {
                if (!context.Request.IsHttps)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
                var path = context.Request.Path;
                if (
                    HttpMethods.IsPost(context.Request.Method)
                    && path.Value
                        is "/api/v1/sessions:authenticateUser"
                            or "/api/lazytuihub.access.v1.SessionService/AuthenticateUser"
                )
                {
                    context.Response.Headers.CacheControl = "no-store";
                    await next(context);
                    return;
                }
                if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                {
                    if (string.Equals(path.Value, "/api/v1/workspace:inspectWorkspaceStatus", StringComparison.Ordinal))
                    {
                        context.Response.Headers.CacheControl = "no-store";
                        await next(context);
                        return;
                    }
                    if (WebRouteGuard.IsPublicStaticOrSpaPath(path))
                    {
                        await next(context);
                        return;
                    }
                }

                context.Response.Headers.CacheControl = "no-store";
                AccessPrincipal principal;
                try
                {
                    principal = AuthenticateRequest(context.Request, authority, mediaTickets);
                }
                catch (AccessRequiredException)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                catch (AccessDeniedException)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
                using (access.Enter(principal))
                    await next(context);
            }
        );
        api.MapGrpcService<SessionEndpoint>();
    }

    private static AccessPrincipal AuthenticateRequest(
        HttpRequest request,
        AccountAuthority authority,
        MediaTicketService mediaTickets
    )
    {
        if (Token(request) is { } token)
            return authority.Authenticate(token, request.Headers[AccountHeader].FirstOrDefault());
        if (mediaTickets.TryAuthenticate(request, out var ticketPrincipal))
            return ticketPrincipal;
        throw new AccessRequiredException();
    }

    internal static string? Token(HttpRequest request) =>
        AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var header)
        && header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            ? header.Parameter
            : null;
}
