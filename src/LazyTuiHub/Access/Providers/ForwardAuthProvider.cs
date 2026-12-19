using System.Security.Cryptography;
using System.Text;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Options;

namespace LazyTuiHub.Access.Providers;

internal sealed class ForwardAuthProvider : IAuthProvider
{
    public const string ProviderId = "forward-auth";
    public const string ProxySecretHeader = "X-LazyTuiHub-Proxy-Secret";

    private readonly IdentityStore store;
    private readonly CidrNetwork[] trustedProxies;
    private readonly byte[]? sharedSecretHash;
    private readonly string userHeader;
    private readonly string displayNameHeader;
    private readonly string groupsHeader;
    private readonly string? adminUser;
    private readonly string loginUri;

    public ForwardAuthProvider(IdentityStore store, IConfiguration configuration)
    {
        this.store = store;
        var section = configuration.GetSection("Access:ForwardAuth");
        var rawCidrs = section.GetSection("TrustedProxies").Get<string[]>() ?? [];
        trustedProxies = rawCidrs.Where(item => !string.IsNullOrWhiteSpace(item)).Select(CidrNetwork.Parse).ToArray();
        var secret = section["SharedSecret"];
        sharedSecretHash = string.IsNullOrEmpty(secret) ? null : SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        if (trustedProxies.Length == 0 && sharedSecretHash is null)
            throw new OptionsValidationException(
                "Access:ForwardAuth",
                typeof(ForwardAuthProvider),
                [
                    "Access:ForwardAuth:Enabled=true requires at least one entry in Access:ForwardAuth:TrustedProxies or a non-empty Access:ForwardAuth:SharedSecret.",
                ]
            );
        userHeader = string.IsNullOrWhiteSpace(section["UserHeader"]) ? "Remote-User" : section["UserHeader"]!.Trim();
        displayNameHeader = string.IsNullOrWhiteSpace(section["DisplayNameHeader"])
            ? "Remote-Name"
            : section["DisplayNameHeader"]!.Trim();
        groupsHeader = string.IsNullOrWhiteSpace(section["GroupsHeader"])
            ? "Remote-Groups"
            : section["GroupsHeader"]!.Trim();
        adminUser = configuration["Access:AdminUser"]?.Trim();
        loginUri = section["LoginUri"]?.Trim() ?? string.Empty;
    }

    private const int ProviderOrder = -10;

    public string Id => ProviderId;
    public int Order => ProviderOrder;

    public ClientAuthDescriptor GetClientDescriptor() =>
        string.IsNullOrEmpty(loginUri)
            ? new(ClientAuthDescriptor.NoneMode, ProviderId, "Trusted Proxy SSO")
            : new(ClientAuthDescriptor.RedirectMode, ProviderId, "Trusted Proxy SSO", loginUri);

    public AuthAttemptResult Authenticate(AccessRequestEnvironment environment)
    {
        var rawUser = environment.Header(userHeader)?.Trim();
        if (!IsTrustedProxy(environment))
        {
            if (!string.IsNullOrEmpty(rawUser))
                return AuthAttemptResult.Deny(
                    "UNTRUSTED_PROXY",
                    "Forward-auth identity headers are only accepted from trusted proxies.",
                    forbidden: true
                );
            return AuthAttemptResult.Abstain;
        }

        if (string.IsNullOrEmpty(rawUser))
            return AuthAttemptResult.Abstain;

        var rawDisplay = environment.Header(displayNameHeader)?.Trim();
        var displayName = string.IsNullOrEmpty(rawDisplay) ? rawUser : rawDisplay;
        var groups = ParseGroups(environment.Header(groupsHeader));
        var isAdmin = !string.IsNullOrEmpty(adminUser) && string.Equals(rawUser, adminUser, StringComparison.Ordinal);
        var principal = store.UpsertExternalPrincipal(
            rawUser,
            displayName,
            adoptUnownedLocalSpace: isAdmin || !store.ListPrincipals().Any(),
            grantAdminControl: isAdmin,
            environment.TimestampUtc.ToUnixTimeSeconds()
        );
        return AuthAttemptResult.Authenticated(
            new AuthenticatedSubject(
                principal.Id,
                principal.Name,
                principal.DisplayName,
                principal.Kind,
                AccessMode.All,
                DefaultSpace: principal.DefaultSpace,
                Groups: groups
            )
        );
    }

    private bool IsTrustedProxy(AccessRequestEnvironment environment)
    {
        if (
            trustedProxies.Length > 0
            && (environment.RemoteIp is null || !trustedProxies.Any(cidr => cidr.Contains(environment.RemoteIp)))
        )
            return false;
        if (sharedSecretHash is not null)
        {
            var provided = environment.Header(ProxySecretHeader);
            if (
                string.IsNullOrEmpty(provided)
                || !CryptographicOperations.FixedTimeEquals(
                    sharedSecretHash,
                    SHA256.HashData(Encoding.UTF8.GetBytes(provided))
                )
            )
                return false;
        }
        return true;
    }

    private static HashSet<string>? ParseGroups(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        var set = raw.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => item.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        return set.Count == 0 ? null : set;
    }
}
