using System.Net.Http.Headers;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Hosting;

namespace LazyTuiHub.Access;

internal static class AccessHosting
{
    internal const string SpaceHeader = "X-LazyTuiHub-Space";
    internal static readonly object AuthenticatedContextKey = new();

    public static void Map(WebApplication app, IEndpointRouteBuilder api)
    {
        var authority = app.Services.GetRequiredService<AccountAuthority>();
        var access = app.Services.GetRequiredService<ResourceAccess>();
        var mediaTickets = app.Services.GetRequiredService<MediaTicketService>();
        var clock = app.Services.GetRequiredService<TimeProvider>();

        if (!authority.AccessEnabled)
        {
            MapLocalWorkspaceMiddleware(app, authority, access, mediaTickets, clock);
            return;
        }

        app.Use(
            (context, next) => HandleAuthenticatedRequestAsync(context, next, authority, access, mediaTickets, clock)
        );
        api.MapGrpcService<SessionEndpoint>();
    }

    private static async Task HandleAuthenticatedRequestAsync(
        HttpContext context,
        RequestDelegate next,
        AccountAuthority authority,
        ResourceAccess access,
        MediaTicketService mediaTickets,
        TimeProvider clock
    )
    {
        if (!context.Request.IsHttps)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (IsPublicEndpoint(context.Request, out var noStore))
        {
            if (noStore)
                context.Response.Headers.CacheControl = "no-store";
            await next(context);
            return;
        }

        context.Response.Headers.CacheControl = "no-store";
        if (!TryEnterPrincipal(context, authority, mediaTickets, clock, out var principal, out var statusCode))
        {
            context.Response.StatusCode = statusCode;
            return;
        }
        using (access.Enter(principal!))
            await ExecuteNextHandlingAccessExceptionsAsync(context, next);
    }

    private static bool IsPublicEndpoint(HttpRequest request, out bool noStore)
    {
        noStore = false;
        var path = request.Path;
        if (
            HttpMethods.IsPost(request.Method)
            && path.Value
                is "/api/v1/sessions:authenticateUser"
                    or "/api/lazytuihub.access.v1.SessionService/AuthenticateUser"
        )
        {
            noStore = true;
            return true;
        }
        if (!(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)))
            return false;
        if (string.Equals(path.Value, "/api/v1/workspace:inspectWorkspaceStatus", StringComparison.Ordinal))
        {
            noStore = true;
            return true;
        }
        return WebRouteGuard.IsPublicStaticOrSpaPath(path);
    }

    private static bool TryEnterPrincipal(
        HttpContext context,
        AccountAuthority authority,
        MediaTicketService mediaTickets,
        TimeProvider clock,
        out AccessPrincipal? principal,
        out int statusCode
    )
    {
        principal = null;
        statusCode = StatusCodes.Status200OK;
        try
        {
            var env = BuildEnvironment(context, clock);
            if (mediaTickets.TryAuthenticate(context.Request, env, out var ticketPrincipal))
            {
                principal = ticketPrincipal;
                return true;
            }
            var authenticated = authority.AuthenticateEnvironment(env);
            context.Items[AuthenticatedContextKey] = authenticated;
            principal = authenticated.Principal;
            return true;
        }
        catch (AccessRequiredException)
        {
            statusCode = StatusCodes.Status401Unauthorized;
            return false;
        }
        catch (AccessDeniedException)
        {
            statusCode = StatusCodes.Status403Forbidden;
            return false;
        }
    }

    private static void MapLocalWorkspaceMiddleware(
        WebApplication app,
        AccountAuthority authority,
        ResourceAccess access,
        MediaTicketService mediaTickets,
        TimeProvider clock
    )
    {
        app.Use(
            async (context, next) =>
            {
                if (WebRouteGuard.IsPublicStaticOrSpaPath(context.Request.Path))
                {
                    await next(context);
                    return;
                }
                if (!TryEnterPrincipal(context, authority, mediaTickets, clock, out var principal, out var statusCode))
                {
                    context.Response.StatusCode = statusCode;
                    return;
                }
                using (access.Enter(principal!))
                    await ExecuteNextHandlingAccessExceptionsAsync(context, next);
            }
        );
    }

    private static async Task ExecuteNextHandlingAccessExceptionsAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (AccessRequiredException) when (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }
        catch (AccessDeniedException) when (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
    }

    internal static AccessRequestEnvironment BuildEnvironment(HttpContext context, TimeProvider clock)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in context.Request.Headers)
        {
            var value = header.Value.ToString();
            if (!string.IsNullOrEmpty(value))
                headers[header.Key] = value;
        }
        return new(
            context.Connection.RemoteIpAddress,
            clock.GetUtcNow(),
            context.Request.IsHttps,
            Token(context.Request),
            context.Request.Headers[SpaceHeader].FirstOrDefault(),
            headers
        );
    }

    internal static string? Token(HttpRequest request) =>
        AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var header)
        && header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            ? header.Parameter
            : null;
}
