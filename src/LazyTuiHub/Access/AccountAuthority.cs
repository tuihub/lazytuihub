using System.Net;
using System.Security.Cryptography;
using LazyTuiHub.Access.Providers;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Access;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LazyTuiHub.Access;

internal sealed class AccountAuthority
{
    private const string PermissionProviderKey = "Access:PermissionProvider";
    private const int MinGeneratedSlugLength = 2;
    private const int MaxGeneratedSlugHyphenIndex = 32;
    private const int MaxGeneratedSlugLength = 48;
    private const int FallbackSlugSuffixLength = 12;

    public static string UsersUri { get; } = ResourceUri.SystemControl("users");
    public static string SpacesUri { get; } = ResourceUri.SystemControl("spaces");
    public static string DevicesUri { get; } = ResourceUri.SystemControl("devices");
    public static string OperationsUri { get; } = ResourceUri.SystemControl("operations");
    public static string FilesystemUri { get; } = ResourceUri.SystemControl("filesystem");

    private readonly PasswordHasher<string> passwords = new();
    private readonly IdentityStore store;
    private readonly IConfiguration configuration;
    private readonly TimeProvider clock;
    private readonly TimeSpan sessionLifetime;
    private readonly List<IAuthProvider> builtInAuthProviders = [];
    private readonly Dictionary<string, IPermissionProvider> builtInPermissionProviders = new(StringComparer.Ordinal);
    private IReadOnlyList<IAuthProvider> activeAuthProviders;
    private IPermissionProvider activePermissionProvider;

    public bool AccessEnabled { get; }
    public bool SupportsPasswordUsers { get; }
    public bool SupportsApiKeys { get; }
    public string PermissionProviderId => activePermissionProvider.Id;
    public bool SupportsDirectGrants => activePermissionProvider.SupportsDirectGrants;
    public ClientAuthDescriptor ClientAuthDescriptor { get; private set; }

    public AccountAuthority(
        SqliteDatabase database,
        IConfiguration configuration,
        TimeProvider clock,
        bool accessEnabled = true
    )
    {
        store = new(database);
        this.configuration = configuration;
        this.clock = clock;
        AccessEnabled = accessEnabled;

        if (!accessEnabled)
        {
            var localAuth = new LocalAuthProvider();
            var localPerm = new LocalPermissionProvider(store);
            builtInAuthProviders.Add(localAuth);
            builtInPermissionProviders[localPerm.Id] = localPerm;
            activeAuthProviders = [localAuth];
            activePermissionProvider = localPerm;
            ClientAuthDescriptor = localAuth.GetClientDescriptor();
            return;
        }

        sessionLifetime = configuration.GetValue<TimeSpan?>("Access:SessionLifetime") ?? TimeSpan.FromHours(8);
        if (sessionLifetime <= TimeSpan.Zero)
            throw new ArgumentException("Access:SessionLifetime must be positive.", nameof(configuration));

        if (configuration.GetValue<bool>("Access:ForwardAuth:Enabled"))
            builtInAuthProviders.Add(new ForwardAuthProvider(store, configuration));

        SupportsPasswordUsers = configuration.GetValue<bool?>("Access:Session:Enabled") ?? true;
        if (SupportsPasswordUsers)
        {
            BootstrapInitialAdminIfNeeded();
            builtInAuthProviders.Add(new FirstPartySessionAuthProvider(store));
        }

        SupportsApiKeys = configuration.GetValue<bool?>("Access:ApiKeys:Enabled") ?? true;
        if (SupportsApiKeys)
            builtInAuthProviders.Add(new ApiKeyAuthProvider(store));

        var strict = new StrictIsolationPermissionProvider(store);
        var direct = new DirectGrantPermissionProvider(store);
        var group = new GroupPolicyPermissionProvider(store, configuration);
        builtInPermissionProviders[strict.Id] = strict;
        builtInPermissionProviders[direct.Id] = direct;
        builtInPermissionProviders[group.Id] = group;

        activeAuthProviders = builtInAuthProviders
            .OrderBy(item => item.Order)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        var configuredPermId = configuration[PermissionProviderKey]?.Trim();
        activePermissionProvider =
            !string.IsNullOrEmpty(configuredPermId)
            && builtInPermissionProviders.TryGetValue(configuredPermId, out var matched)
                ? matched
                : direct;
        ClientAuthDescriptor = ResolvePrimaryClientDescriptor(activeAuthProviders);
    }

    public void BindPluginProviders(PluginRuntime plugins, IServiceProvider services)
    {
        var allAuth = new Dictionary<string, IAuthProvider>(StringComparer.Ordinal);
        foreach (var builtIn in builtInAuthProviders)
            allAuth[builtIn.Id] = builtIn;
        foreach (var pluginProvider in plugins.ResolveActiveAuthProviders(services))
        {
            if (allAuth.ContainsKey(pluginProvider.Id))
                throw new OptionsValidationException(
                    "Access:AuthProviders",
                    typeof(AccountAuthority),
                    [$"Auth provider ID '{pluginProvider.Id}' conflicts with an existing provider."]
                );
            allAuth[pluginProvider.Id] = pluginProvider;
        }

        var missingAuth = (configuration.GetSection("Access:RequiredAuthProviders").Get<string[]>() ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .FirstOrDefault(requiredId => !allAuth.ContainsKey(requiredId));
        if (missingAuth is not null)
            throw new OptionsValidationException(
                "Access:RequiredAuthProviders",
                typeof(AccountAuthority),
                [$"Required auth provider '{missingAuth}' is not active."]
            );

        activeAuthProviders = allAuth
            .Values.OrderBy(item => item.Order)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();

        var allPermissions = new Dictionary<string, IPermissionProvider>(
            builtInPermissionProviders,
            StringComparer.Ordinal
        );
        foreach (var pluginPerm in plugins.ResolveActivePermissionProviders(services))
        {
            if (allPermissions.ContainsKey(pluginPerm.Id))
                throw new OptionsValidationException(
                    PermissionProviderKey,
                    typeof(AccountAuthority),
                    [$"Permission provider ID '{pluginPerm.Id}' conflicts with an existing provider."]
                );
            allPermissions[pluginPerm.Id] = pluginPerm;
        }

        var requestedPermId = configuration[PermissionProviderKey]?.Trim();
        var defaultPermId = AccessEnabled
            ? DirectGrantPermissionProvider.ProviderId
            : LocalPermissionProvider.ProviderId;
        var targetPermId = string.IsNullOrEmpty(requestedPermId) ? defaultPermId : requestedPermId;
        if (!allPermissions.TryGetValue(targetPermId, out var selected))
            throw new OptionsValidationException(
                PermissionProviderKey,
                typeof(AccountAuthority),
                [$"Configured permission provider '{targetPermId}' is not registered or not active."]
            );

        activePermissionProvider = selected;
        ClientAuthDescriptor = ResolvePrimaryClientDescriptor(activeAuthProviders);
    }

    public IssuedSession Login(string name, string password)
    {
        if (!AccessEnabled || !SupportsPasswordUsers)
            throw new AccessRequiredException();

        var found = store.FindPasswordRecord(name);
        if (found is null)
            throw new AccessRequiredException();
        var (principal, hash) = found.Value;
        if (passwords.VerifyHashedPassword(principal.Id, hash, password) == PasswordVerificationResult.Failed)
            throw new AccessRequiredException();

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        var expires = now.Add(sessionLifetime);
        store.SaveSession(token, principal.Id, expires.ToUnixTimeSeconds(), now.ToUnixTimeSeconds());
        return new(token, principal.DefaultSpace, expires);
    }

    public void RevokeSession(string token) => store.DeleteSession(token);

    public AccessPrincipal Authenticate(string token, string? targetSpace = null)
    {
        var env = new AccessRequestEnvironment(
            IPAddress.Loopback,
            clock.GetUtcNow(),
            IsHttps: true,
            BearerToken: token,
            RequestedSpace: targetSpace
        );
        return AuthenticateEnvironment(env).Principal;
    }

    public AuthenticatedContext AuthenticateEnvironment(AccessRequestEnvironment environment)
    {
        foreach (var provider in activeAuthProviders)
        {
            var attempt = provider.Authenticate(environment);
            if (attempt.Status == AuthAttemptStatus.Abstain)
                continue;
            if (attempt.Status == AuthAttemptStatus.Deny)
                throw attempt.Forbidden ? new AccessDeniedException() : new AccessRequiredException();
            if (attempt.Subject is null)
                throw new AccessRequiredException();
            return Materialize(attempt.Subject, environment, provider.Id, attempt.SingleReadResourceUri);
        }
        throw new AccessRequiredException();
    }

    public AccessPrincipal AuthenticateMediaTicket(
        string principalId,
        string space,
        string requiredReadUri,
        IReadOnlySet<string>? groups,
        AccessRequestEnvironment environment
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(principalId);
        if (!ResourceUri.IsSpaceId(space))
            throw new AccessDeniedException();
        var canonicalUri = ResourceUri.Canonical(requiredReadUri);

        if (!AccessEnabled)
        {
            if (store.FindSpace(space) is null)
                throw new AccessDeniedException();
            return new(
                ResourceAccess.LocalSpace,
                space,
                () => [new(canonicalUri, AccessMode.Read)],
                AccessMode.Read,
                "Local",
                LocalAuthProvider.ProviderId
            );
        }

        var stored = store.FindPrincipalById(principalId) ?? throw new AccessRequiredException();
        var subject = new AuthenticatedSubject(
            stored.Id,
            stored.Name,
            stored.DisplayName,
            stored.Kind,
            AccessMode.All,
            DefaultSpace: stored.DefaultSpace,
            Groups: groups
        );
        var grants = activePermissionProvider.ResolveGrants(subject, space, environment);
        var live = new AccessPrincipal(subject.PrincipalId, space, () => grants, subject.MaxMode, subject.DisplayName);
        if (!live.Allows(canonicalUri, AccessMode.Read))
            throw new AccessDeniedException();
        return new(
            subject.PrincipalId,
            space,
            () => [new(canonicalUri, AccessMode.Read)],
            AccessMode.Read,
            subject.DisplayName,
            "media-ticket"
        );
    }

    public WorkspaceIdentity BuildIdentity(AuthenticatedContext auth)
    {
        var grants = auth.Principal.Grants();
        var mappedGrants = grants
            .Select(grant =>
            {
                var isDeny = grant.Deny != AccessMode.None;
                var mask = isDeny ? grant.Deny : grant.Allow;
                return new WorkspaceGrant(
                    grant.Uri,
                    mask.HasFlag(AccessMode.Read),
                    mask.HasFlag(AccessMode.Write),
                    mask.HasFlag(AccessMode.Manage),
                    isDeny
                );
            })
            .ToArray();
        var canCreateSpaces = !AccessEnabled || auth.Principal.Allows(SpacesUri, AccessMode.Write);
        return new(
            auth.Subject.Username,
            auth.Principal.Space,
            auth.Subject.ExpiresAt,
            mappedGrants,
            auth.Principal.ManagesSpace,
            auth.Subject.PrincipalId,
            auth.Subject.DisplayName,
            auth.AuthProviderId,
            IdentityStore.FormatMode(auth.Principal.MaxMode),
            canCreateSpaces
        );
    }

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(AuthenticatedContext auth) =>
        activePermissionProvider.ListAccessibleSpaces(auth.Subject, auth.Environment);

    public AccessibleSpace CreateWorkspaceSpace(
        AccessPrincipal actor,
        string displayName,
        string? spaceId = null,
        bool isShared = false
    )
    {
        if (AccessEnabled && !actor.Allows(SpacesUri, AccessMode.Write))
            throw new AccessDeniedException();
        var trimmedDisplay = displayName.Trim();
        if (string.IsNullOrEmpty(trimmedDisplay))
            throw new ArgumentException("Space display name is required.", nameof(displayName));

        var resolvedId = string.IsNullOrWhiteSpace(spaceId)
            ? GenerateSpaceId(trimmedDisplay)
            : ResourceUri.ValidateSpaceId(spaceId.Trim());
        var owner = !AccessEnabled || isShared ? null : actor.User;
        var initialManager = AccessEnabled && isShared && SupportsDirectGrants ? actor.User : null;
        var created = store.CreateSpace(
            resolvedId,
            trimmedDisplay,
            owner,
            clock.GetUtcNow().ToUnixTimeSeconds(),
            initialManager
        );
        return new(
            created.Id,
            created.DisplayName,
            IsDefault: false,
            CanManage: !AccessEnabled || owner is not null || actor.Allows(SpacesUri, AccessMode.Manage),
            IsShared: created.OwnerPrincipal is null
        );
    }

    public (string User, string Space) CreateUser(AccessPrincipal actor, string name, string password)
    {
        var created = CreateUserRecord(actor, name, password);
        return (created.UserId, created.DefaultSpace);
    }

    public ManagedUserRecord CreateUserRecord(AccessPrincipal actor, string name, string password)
    {
        if (!AccessEnabled || !SupportsPasswordUsers)
            throw new InvalidOperationException("Password user creation is not enabled on this workspace.");
        if (!actor.Allows(UsersUri, AccessMode.Write))
            throw new AccessDeniedException();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrEmpty(password);

        var trimmed = name.Trim();
        using var connection = store.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var created = IdentityStore.InsertPrincipalWithSpace(
            connection,
            transaction,
            trimmed,
            trimmed,
            PrincipalKind.User,
            adoptUnownedLocalSpace: false,
            clock.GetUtcNow().ToUnixTimeSeconds()
        );
        IdentityStore.SavePasswordHash(
            connection,
            transaction,
            created.Id,
            passwords.HashPassword(created.Id, password)
        );
        transaction.Commit();
        return new(created.Id, created.Name, created.DefaultSpace);
    }

    public void SetDeviceOwner(AccessPrincipal actor, string device, string username) =>
        _ = AssignDeviceOwnerRecord(actor, device, username);

    public ManagedDeviceRecord AssignDeviceOwnerRecord(AccessPrincipal actor, string device, string username)
    {
        if (!AccessEnabled)
            throw new InvalidOperationException("Access control is disabled on this workspace.");
        if (!actor.Allows(DevicesUri, AccessMode.Write))
            throw new AccessDeniedException();
        var trimmedDevice = device.Trim();
        var trimmedUser = username.Trim();
        _ = ResourceUri.DeviceJobs(trimmedDevice);
        using var connection = store.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var owner = IdentityStore.FindPrincipalByName(connection, transaction, trimmedUser)
            ?? throw new KeyNotFoundException("The user does not exist.");
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO _sys_access_devices(id, owner) VALUES ($device, $user)
            ON CONFLICT(id) DO UPDATE SET owner = excluded.owner
            """;
        command.AddValue("$device", trimmedDevice);
        command.AddValue("$user", owner.Id);
        command.ExecuteNonQuery();
        transaction.Commit();
        return new(trimmedDevice, owner.Name, owner.DefaultSpace);
    }

    public IssuedGrantRecord SetGrant(
        AccessPrincipal actor,
        string subject,
        string uri,
        AccessMode mode,
        string subjectKind = IdentityStore.PrincipalSubjectKind,
        bool isDeny = false,
        AuthenticatedContext? authContext = null
    )
    {
        if (!AccessEnabled || !SupportsDirectGrants)
            throw new InvalidOperationException(
                "Direct resource grants are disabled by the active permission provider."
            );

        var normalizedKind = GrantControlPolicy.NormalizeSubjectKind(subjectKind);
        var canonical = ResourceUri.Canonical(uri.Trim());
        if (
            !GrantControlPolicy.TryResolveControl(
                canonical,
                out var controlUri,
                out var controlMode,
                out var scopedAccount
            )
        )
            throw new AccessDeniedException();
        if (!CanControlGrant(actor, controlUri, controlMode, scopedAccount, authContext))
            throw new AccessDeniedException();

        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        var trimmedSubject = subject.Trim();

        using var connection = store.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        string subjectId;
        string displaySubject;
        if (string.Equals(normalizedKind, IdentityStore.GroupSubjectKind, StringComparison.Ordinal))
        {
            subjectId = trimmedSubject;
            displaySubject = trimmedSubject;
        }
        else
        {
            var principal = IdentityStore.FindPrincipalByName(connection, transaction, trimmedSubject)
                ?? throw new KeyNotFoundException("The user does not exist.");
            subjectId = principal.Id;
            displaySubject = principal.Name;
        }

        var allowMode = !isDeny ? mode : AccessMode.None;
        var denyMode = isDeny ? mode : AccessMode.None;
        IdentityStore.WritePolicyRule(
            connection,
            transaction,
            normalizedKind,
            subjectId,
            canonical,
            allowMode,
            denyMode
        );
        transaction.Commit();

        var effective = isDeny ? denyMode : allowMode;
        return new(
            displaySubject,
            canonical,
            effective.HasFlag(AccessMode.Read),
            effective.HasFlag(AccessMode.Write),
            effective.HasFlag(AccessMode.Manage),
            isDeny && mode != AccessMode.None,
            normalizedKind
        );
    }

    public IssuedApiKeyRecord CreateApiKey(
        AccessPrincipal actor,
        string displayName,
        AccessMode maxMode,
        string? scopedSpace = null,
        int? ttlHours = null
    )
    {
        if (!AccessEnabled || !SupportsApiKeys)
            throw new InvalidOperationException("API keys are not enabled on this workspace.");
        var trimmedName = displayName.Trim();
        if (string.IsNullOrEmpty(trimmedName))
            throw new ArgumentException("API key display name is required.", nameof(displayName));
        if (maxMode == AccessMode.None)
            throw new ArgumentException("API key max mode cannot be none.", nameof(maxMode));
        if ((maxMode & ~actor.MaxMode) != AccessMode.None)
            throw new AccessDeniedException();

        string? normalizedScope = null;
        if (!string.IsNullOrWhiteSpace(scopedSpace))
        {
            normalizedScope = ResourceUri.ValidateSpaceId(scopedSpace.Trim());
            if (store.FindSpace(normalizedScope) is null)
                throw new KeyNotFoundException("The requested workspace space does not exist.");
        }

        var now = clock.GetUtcNow();
        long? expiresUnix = ttlHours is > 0 ? now.AddHours(ttlHours.Value).ToUnixTimeSeconds() : null;
        var principal = store.FindPrincipalById(actor.User) ?? throw new AccessRequiredException();
        var id = Guid.NewGuid().ToString("N");
        var rawToken = ApiKeyAuthProvider.Prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var stored = store.InsertApiKey(
            id,
            trimmedName,
            rawToken,
            principal.Id,
            principal.Name,
            maxMode,
            normalizedScope,
            expiresUnix,
            now.ToUnixTimeSeconds()
        );
        return new(rawToken, ToManagedApiKey(stored));
    }

    public void RevokeApiKey(AccessPrincipal actor, string keyId)
    {
        if (!AccessEnabled || !SupportsApiKeys)
            throw new InvalidOperationException("API keys are not enabled on this workspace.");
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        var trimmed = keyId.Trim();
        var isAdmin = actor.Allows(UsersUri, AccessMode.Write);
        if (!store.DeleteApiKey(trimmed, isAdmin ? null : actor.User))
            throw new KeyNotFoundException("The API key does not exist.");
    }

    public AccessManagementSnapshot InspectManagement(AccessPrincipal actor, AuthenticatedContext? authContext = null)
    {
        var spaces = authContext is not null
            ? ListAccessibleSpaces(authContext)
            : store
                .ListSpaces()
                .Select(item => new AccessibleSpace(
                    item.Id,
                    item.DisplayName,
                    string.Equals(item.Id, ResourceAccess.LocalSpace, StringComparison.Ordinal),
                    !AccessEnabled || actor.Allows(ResourceUri.SpaceRoot(item.Id), AccessMode.Manage),
                    item.OwnerPrincipal is null
                ))
                .ToArray();

        if (!AccessEnabled)
        {
            return new(
                AccessEnabled: false,
                CanManageUsers: false,
                CanManageDevices: false,
                CanManageSpaceGrants: false,
                OwnedDevices: [],
                Users: [],
                Devices: [],
                IssuedGrants: [],
                PermissionProviderId: PermissionProviderId,
                SupportsDirectGrants: false,
                SupportsPasswordUsers: false,
                SupportsApiKeys: false,
                Spaces: spaces,
                ApiKeys: []
            );
        }

        var canManageUsers = actor.Allows(UsersUri, AccessMode.Write);
        var canManageDevices = actor.Allows(DevicesUri, AccessMode.Write);
        var canManageSpaceGrants =
            SupportsDirectGrants
            && CanControlGrant(actor, ResourceUri.SpaceRoot(actor.Space), AccessMode.Manage, actor.Space, authContext);
        var principals = store.ListPrincipals();
        var principalNames = principals.ToDictionary(item => item.Id, item => item.Name, StringComparer.Ordinal);
        var users = canManageUsers
            ? principals.Select(item => new ManagedUserRecord(item.Id, item.Name, item.DefaultSpace)).ToArray()
            : [];
        var devices = ReadDevices(canManageDevices ? null : actor.User);
        var ownedDevices = devices
            .Where(item => actor.Allows(ResourceUri.DeviceRoot(item.Device), AccessMode.Manage))
            .Select(item => item.Device)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var issuedGrants = SupportsDirectGrants ? ReadControllableGrants(actor, principalNames, authContext) : [];
        var keyOwnerFilter = canManageUsers ? null : actor.User;
        var apiKeys = SupportsApiKeys ? store.ListApiKeys(keyOwnerFilter).Select(ToManagedApiKey).ToArray() : [];

        return new(
            AccessEnabled: true,
            CanManageUsers: canManageUsers,
            CanManageDevices: canManageDevices,
            CanManageSpaceGrants: canManageSpaceGrants,
            OwnedDevices: ownedDevices,
            Users: users,
            Devices: devices,
            IssuedGrants: issuedGrants,
            PermissionProviderId: PermissionProviderId,
            SupportsDirectGrants: SupportsDirectGrants,
            SupportsPasswordUsers: SupportsPasswordUsers,
            SupportsApiKeys: SupportsApiKeys,
            Spaces: spaces,
            ApiKeys: apiKeys
        );
    }

    private AuthenticatedContext Materialize(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment,
        string authProviderId,
        string? singleReadResourceUri
    )
    {
        var requested = environment.RequestedSpace?.Trim();
        if (string.IsNullOrEmpty(requested))
            requested = null;
        if (requested is not null && !ResourceUri.IsSpaceId(requested))
            throw new AccessDeniedException();

        string targetSpace;
        if (subject.PinnedSpace is not null)
        {
            if (requested is not null && !string.Equals(requested, subject.PinnedSpace, StringComparison.Ordinal))
                throw new AccessDeniedException();
            targetSpace = subject.PinnedSpace;
        }
        else
        {
            targetSpace = requested ?? subject.DefaultSpace ?? ResourceAccess.LocalSpace;
        }

        IReadOnlyList<UriGrant> compiledGrants = singleReadResourceUri is not null
            ? [new(singleReadResourceUri, AccessMode.Read)]
            : activePermissionProvider.ResolveGrants(subject, targetSpace, environment);

        var principal = new AccessPrincipal(
            subject.PrincipalId,
            targetSpace,
            () => compiledGrants,
            subject.MaxMode,
            subject.DisplayName,
            authProviderId
        );
        return new(subject, principal, authProviderId, environment);
    }

    private void BootstrapInitialAdminIfNeeded()
    {
        if (store.HasAnyPasswordUsers())
            return;

        var name = configuration["Access:AdminUser"]
            ?? throw new InvalidOperationException("Access:AdminUser is required to initialize this authority.");
        var password = configuration["Access:AdminPassword"]
            ?? throw new InvalidOperationException("Access:AdminPassword is required to initialize this authority.");

        using var connection = store.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var existing = IdentityStore.FindPrincipalByName(connection, transaction, name.Trim());
        var admin = existing
            ?? IdentityStore.InsertPrincipalWithSpace(
                connection,
                transaction,
                name,
                name,
                PrincipalKind.User,
                adoptUnownedLocalSpace: true,
                clock.GetUtcNow().ToUnixTimeSeconds()
            );
        IdentityStore.SavePasswordHash(connection, transaction, admin.Id, passwords.HashPassword(admin.Id, password));
        IdentityStore.WriteAdminSystemRules(connection, transaction, admin.Id);
        transaction.Commit();
    }

    private ManagedDeviceRecord[] ReadDevices(string? ownerPrincipalId)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT d.id, p.name, p.default_space
            FROM _sys_access_devices d
            JOIN _sys_access_principals p ON d.owner = p.id
            WHERE ($owner IS NULL OR d.owner = $owner)
            ORDER BY d.id
            """;
        command.AddValue("$owner", (object?)ownerPrincipalId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var idCol = reader.GetOrdinal("id");
        var nameCol = reader.GetOrdinal("name");
        var spaceCol = reader.GetOrdinal("default_space");
        var list = new List<ManagedDeviceRecord>();
        while (reader.Read())
            list.Add(new(reader.GetString(idCol), reader.GetString(nameCol), reader.GetString(spaceCol)));
        return list.ToArray();
    }

    private IssuedGrantRecord[] ReadControllableGrants(
        AccessPrincipal actor,
        Dictionary<string, string> principalNames,
        AuthenticatedContext? authContext
    )
    {
        var results = new List<IssuedGrantRecord>();
        foreach (var rule in store.ListAllPolicyRules())
        {
            if (
                !GrantControlPolicy.TryResolveControl(
                    rule.Uri,
                    out var controlUri,
                    out var controlMode,
                    out var scopedSpace
                )
            )
                continue;
            if (scopedSpace is not null && !string.Equals(scopedSpace, actor.Space, StringComparison.Ordinal))
                continue;
            if (!CanControlGrant(actor, controlUri, controlMode, scopedSpace, authContext))
                continue;
            var displaySubject = string.Equals(
                rule.SubjectKind,
                IdentityStore.GroupSubjectKind,
                StringComparison.Ordinal
            )
                ? rule.SubjectId
                : principalNames.GetValueOrDefault(rule.SubjectId, rule.SubjectId);
            if (rule.Allow != AccessMode.None)
                results.Add(
                    new(
                        displaySubject,
                        rule.Uri,
                        rule.Allow.HasFlag(AccessMode.Read),
                        rule.Allow.HasFlag(AccessMode.Write),
                        rule.Allow.HasFlag(AccessMode.Manage),
                        IsDeny: false,
                        SubjectKind: rule.SubjectKind
                    )
                );
            if (rule.Deny != AccessMode.None)
                results.Add(
                    new(
                        displaySubject,
                        rule.Uri,
                        rule.Deny.HasFlag(AccessMode.Read),
                        rule.Deny.HasFlag(AccessMode.Write),
                        rule.Deny.HasFlag(AccessMode.Manage),
                        IsDeny: true,
                        SubjectKind: rule.SubjectKind
                    )
                );
        }
        return results.ToArray();
    }

    private bool CanControlGrant(
        AccessPrincipal actor,
        string controlUri,
        AccessMode controlMode,
        string? scopedSpace,
        AuthenticatedContext? authContext
    )
    {
        if ((actor.MaxMode & controlMode) != controlMode)
            return false;
        if (scopedSpace is null)
            return actor.Allows(controlUri, controlMode);
        if (
            authContext?.Subject.PinnedSpace is { } pinned
            && !string.Equals(pinned, scopedSpace, StringComparison.Ordinal)
        )
            return false;
        if (string.Equals(scopedSpace, actor.Space, StringComparison.Ordinal))
        {
            if (actor.Allows(controlUri, controlMode))
                return true;
        }
        else if (AllowsInDifferentSpace(actor, controlUri, controlMode, scopedSpace, authContext))
        {
            return true;
        }
        return store.FindSpace(scopedSpace) is { OwnerPrincipal: null } && actor.Allows(SpacesUri, AccessMode.Manage);
    }

    private bool AllowsInDifferentSpace(
        AccessPrincipal actor,
        string controlUri,
        AccessMode controlMode,
        string scopedSpace,
        AuthenticatedContext? authContext
    )
    {
        var subject = ResolveSubjectForGrantCheck(actor, authContext);
        if (subject is null)
            return false;
        var env = authContext?.Environment
            ?? new AccessRequestEnvironment(IPAddress.Loopback, clock.GetUtcNow(), IsHttps: true);
        var grants = activePermissionProvider.ResolveGrants(subject, scopedSpace, env);
        var scoped = new AccessPrincipal(actor.User, scopedSpace, () => grants, actor.MaxMode);
        return scoped.Allows(controlUri, controlMode);
    }

    private AuthenticatedSubject? ResolveSubjectForGrantCheck(AccessPrincipal actor, AuthenticatedContext? authContext)
    {
        if (authContext is not null && string.Equals(authContext.Principal.User, actor.User, StringComparison.Ordinal))
            return authContext.Subject;
        var stored = store.FindPrincipalById(actor.User);
        return stored is null
            ? null
            : new AuthenticatedSubject(
                stored.Id,
                stored.Name,
                stored.DisplayName,
                stored.Kind,
                actor.MaxMode,
                DefaultSpace: stored.DefaultSpace
            );
    }

    public ValueTask<AuthorizationFlowRecord> InitiateAuthorizationAsync(
        AccessPrincipal actor,
        AuthorizationRequest request,
        AuthenticatedContext? authContext = null,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, env) = ResolveActorContext(actor, authContext);
        return activePermissionProvider.InitiateAuthorizationAsync(subject, request, env, cancellationToken);
    }

    public ValueTask<IReadOnlyList<AuthorizationFlowRecord>> ListAuthorizationFlowsAsync(
        AccessPrincipal actor,
        AuthorizationFlowQuery query,
        AuthenticatedContext? authContext = null,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, env) = ResolveActorContext(actor, authContext);
        return activePermissionProvider.ListAuthorizationFlowsAsync(subject, query, env, cancellationToken);
    }

    public ValueTask<AuthorizationFlowRecord?> GetAuthorizationFlowAsync(
        AccessPrincipal actor,
        string flowId,
        AuthenticatedContext? authContext = null,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, env) = ResolveActorContext(actor, authContext);
        return activePermissionProvider.GetAuthorizationFlowAsync(subject, flowId, env, cancellationToken);
    }

    public ValueTask<AuthorizationFlowRecord> ResolveAuthorizationFlowAsync(
        AccessPrincipal actor,
        string flowId,
        AuthorizationDecision decision,
        AuthenticatedContext? authContext = null,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, env) = ResolveActorContext(actor, authContext);
        return activePermissionProvider.ResolveAuthorizationFlowAsync(
            subject,
            flowId,
            decision,
            env,
            cancellationToken
        );
    }

    private (AuthenticatedSubject Subject, AccessRequestEnvironment Environment) ResolveActorContext(
        AccessPrincipal actor,
        AuthenticatedContext? authContext
    )
    {
        var env = authContext?.Environment
            ?? new AccessRequestEnvironment(IPAddress.Loopback, clock.GetUtcNow(), IsHttps: AccessEnabled);
        if (!AccessEnabled)
        {
            return (
                new AuthenticatedSubject(
                    actor.User,
                    actor.User,
                    actor.DisplayName ?? "Local",
                    PrincipalKind.User,
                    actor.MaxMode,
                    DefaultSpace: actor.Space
                ),
                env
            );
        }
        var subject = ResolveSubjectForGrantCheck(actor, authContext) ?? throw new AccessRequiredException();
        return (subject, env);
    }

    private static ClientAuthDescriptor ResolvePrimaryClientDescriptor(IReadOnlyList<IAuthProvider> providers)
    {
        foreach (var provider in providers)
        {
            if (string.Equals(provider.Id, ApiKeyAuthProvider.ProviderId, StringComparison.Ordinal))
                continue;
            return provider.GetClientDescriptor();
        }
        return providers.Count > 0
            ? providers[0].GetClientDescriptor()
            : new(ClientAuthDescriptor.NoneMode, LocalAuthProvider.ProviderId, "Local Space");
    }

    private static string GenerateSpaceId(string displayName)
    {
        var chars = new List<char>(displayName.Length);
        var lastHyphen = false;
        foreach (var ch in displayName)
        {
            var ascii = ch is >= 'A' and <= 'Z' ? (char)(ch + ('a' - 'A')) : ch;
            if (ascii is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                chars.Add(ascii);
                lastHyphen = false;
            }
            else if (chars.Count > 0 && !lastHyphen && chars.Count < MaxGeneratedSlugHyphenIndex)
            {
                chars.Add('-');
                lastHyphen = true;
            }
        }
        while (chars.Count > 0 && chars[^1] == '-')
            chars.RemoveAt(chars.Count - 1);
        if (chars.Count is >= MinGeneratedSlugLength and <= MaxGeneratedSlugLength)
        {
            var candidate = new string(chars.ToArray());
            if (ResourceUri.IsSpaceId(candidate))
                return candidate;
        }
        return "sp-" + Guid.NewGuid().ToString("N")[..FallbackSlugSuffixLength];
    }

    private static ManagedApiKeyRecord ToManagedApiKey(StoredApiKey key) =>
        new(
            key.Id,
            key.Name,
            key.PrincipalName,
            IdentityStore.FormatMode(key.MaxMode),
            key.ScopedSpace ?? string.Empty,
            key.ExpiresUnix is { } exp ? DateTimeOffset.FromUnixTimeSeconds(exp) : null,
            DateTimeOffset.FromUnixTimeSeconds(key.CreatedAtUnix)
        );
}
