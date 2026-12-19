using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace LazyTuiHub.Access;

internal sealed class MediaTicketService(
    IDataProtectionProvider dataProtection,
    ResourceAccess access,
    TimeProvider clock,
    IHttpContextAccessor httpContextAccessor,
    AccountAuthority? authority = null
) : IMediaTicketService
{
    private const string ProtectorPurpose = "LazyTuiHub.MediaTicket.v1";
    private const string QueryParameterName = "ticket";
    private const int TicketLifetimeHours = 2;

    private readonly IDataProtector protector = dataProtection.CreateProtector(ProtectorPurpose);

    public string SignPath(string path, string requiredReadUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(requiredReadUri);
        if (authority is null)
            return path;
        if (
            !authority.AccessEnabled && string.Equals(access.Space, ResourceAccess.LocalSpace, StringComparison.Ordinal)
        )
            return path;

        var queryIndex = path.IndexOf('?', StringComparison.Ordinal);
        var requestPath = queryIndex >= 0 ? path[..queryIndex] : path;
        var principal = access.CurrentPrincipal;
        string[]? groups = null;
        if (
            httpContextAccessor.HttpContext?.Items.TryGetValue(AccessHosting.AuthenticatedContextKey, out var obj)
                == true
            && obj is AuthenticatedContext auth
            && auth.Subject.Groups is { Count: > 0 } subjectGroups
        )
            groups = subjectGroups.Order(StringComparer.Ordinal).ToArray();

        var payload = new TicketPayload(
            principal.User,
            access.Space,
            requestPath,
            ResourceUri.Canonical(requiredReadUri),
            clock.GetUtcNow().AddHours(TicketLifetimeHours).ToUnixTimeSeconds(),
            groups
        );
        var encoded = WebEncoders.Base64UrlEncode(protector.Protect(JsonSerializer.SerializeToUtf8Bytes(payload)));
        return $"{path}{(queryIndex >= 0 ? '&' : '?')}{QueryParameterName}={encoded}";
    }

    public bool TryAuthenticate(
        HttpRequest request,
        AccessRequestEnvironment environment,
        [NotNullWhen(true)] out AccessPrincipal? principal
    )
    {
        principal = null;
        if (authority is null || !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)))
            return false;

        var raw = request.Query[QueryParameterName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        TicketPayload payload;
        try
        {
            var rawBytes = protector.Unprotect(WebEncoders.Base64UrlDecode(raw));
            payload = JsonSerializer.Deserialize<TicketPayload>(rawBytes) ?? throw new AccessRequiredException();
        }
        catch (Exception error)
            when (error is CryptographicException or FormatException or JsonException or ArgumentException)
        {
            throw new AccessRequiredException();
        }

        if (payload.ExpiresUnix <= clock.GetUtcNow().ToUnixTimeSeconds())
            throw new AccessRequiredException();
        if (!string.Equals(payload.Path, request.Path.Value, StringComparison.Ordinal))
            throw new AccessDeniedException();

        IReadOnlySet<string>? groups = payload.Groups is { Length: > 0 }
            ? payload.Groups.ToHashSet(StringComparer.Ordinal)
            : null;
        principal = authority.AuthenticateMediaTicket(payload.User, payload.Space, payload.Uri, groups, environment);
        return true;
    }

    private sealed record TicketPayload(
        string User,
        string Space,
        string Path,
        string Uri,
        long ExpiresUnix,
        string[]? Groups = null
    );
}
