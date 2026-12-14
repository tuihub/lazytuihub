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
        if (access.IsSingleAccount || authority is null)
            return path;

        var queryIndex = path.IndexOf('?', StringComparison.Ordinal);
        var requestPath = queryIndex >= 0 ? path[..queryIndex] : path;
        var principal = access.CurrentPrincipal;
        var payload = new TicketPayload(
            principal.User,
            access.Account,
            requestPath,
            ResourceUri.Canonical(requiredReadUri),
            clock.GetUtcNow().AddHours(TicketLifetimeHours).ToUnixTimeSeconds()
        );
        var encoded = WebEncoders.Base64UrlEncode(protector.Protect(JsonSerializer.SerializeToUtf8Bytes(payload)));
        return $"{path}{(queryIndex >= 0 ? '&' : '?')}{QueryParameterName}={encoded}";
    }

    public bool TryAuthenticate(HttpRequest request, [NotNullWhen(true)] out AccessPrincipal? principal)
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

        principal = authority.AuthenticateMediaTicket(payload.User, payload.Account, payload.Uri);
        return true;
    }

    private sealed record TicketPayload(string User, string Account, string Path, string Uri, long ExpiresUnix);
}
