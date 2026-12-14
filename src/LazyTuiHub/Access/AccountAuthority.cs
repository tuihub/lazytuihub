using System.Security.Cryptography;
using System.Text;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Web.Access;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Access;

internal sealed class AccountAuthority
{
    private const string NameParameter = "$name";
    private const string UserParameter = "$user";
    private const string DigestParameter = "$digest";
    private const string IdColumn = "id";
    private const string NameColumn = "name";
    private const string AccountColumn = "account";
    public static string UsersUri { get; } = ResourceUri.SystemControl("users");
    public static string DevicesUri { get; } = ResourceUri.SystemControl("devices");
    public static string OperationsUri { get; } = ResourceUri.SystemControl("operations");
    private readonly PasswordHasher<string> passwords = new();
    private readonly SqliteDatabase database;
    private readonly TimeProvider clock;
    private readonly TimeSpan lifetime;

    public AccountAuthority(SqliteDatabase database, IConfiguration configuration, TimeProvider clock)
    {
        this.database = database;
        this.clock = clock;
        lifetime = configuration.GetValue<TimeSpan?>("Access:SessionLifetime") ?? TimeSpan.FromHours(8);
        if (lifetime <= TimeSpan.Zero)
            throw new ArgumentException("Access:SessionLifetime must be positive.", nameof(configuration));
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM _sys_access_users)";
        if ((long)command.ExecuteScalar()! == 0)
        {
            var name = configuration["Access:AdminUser"]
                ?? throw new InvalidOperationException("Access:AdminUser is required to initialize this authority.");
            var password = configuration["Access:AdminPassword"]
                ?? throw new InvalidOperationException(
                    "Access:AdminPassword is required to initialize this authority."
                );
            var user = InsertUser(connection, transaction, name, password);
            WriteGrant(connection, transaction, user.Id, UsersUri, AccessMode.Write);
            WriteGrant(connection, transaction, user.Id, DevicesUri, AccessMode.Write);
            WriteGrant(connection, transaction, user.Id, OperationsUri, AccessMode.Write);
        }
        transaction.Commit();
    }

    public IssuedSession Login(string name, string password)
    {
        using var connection = database.Open();
        User user;
        using (var account = connection.CreateCommand())
        {
            account.CommandText = "SELECT id, account, password_hash FROM _sys_access_users WHERE name = $name";
            account.AddValue(NameParameter, name);
            using var reader = account.ExecuteReader();
            if (!reader.Read())
                throw new AccessRequiredException();
            user = new(
                reader.GetString(reader.GetOrdinal(IdColumn)),
                reader.GetString(reader.GetOrdinal(AccountColumn)),
                reader.GetString(reader.GetOrdinal("password_hash"))
            );
        }
        if (passwords.VerifyHashedPassword(user.Id, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            throw new AccessRequiredException();

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        var expires = now.Add(lifetime);
        using (var prune = connection.CreateCommand())
        {
            prune.CommandText = "DELETE FROM _sys_access_sessions WHERE expires <= $now";
            prune.AddValue("$now", now.ToUnixTimeSeconds());
            prune.ExecuteNonQuery();
        }
        using var record = connection.CreateCommand();
        record.CommandText = "INSERT INTO _sys_access_sessions VALUES ($digest, $user, $expires)";
        record.AddValue(DigestParameter, Digest(token));
        record.AddValue(UserParameter, user.Id);
        record.AddValue("$expires", expires.ToUnixTimeSeconds());
        record.ExecuteNonQuery();
        return new(token, user.Account, expires);
    }

    public AccessPrincipal Authenticate(string token, string? targetAccount = null)
    {
        using var connection = database.Open();
        var user = SessionUser(connection, null, token);
        if (targetAccount is not null && !ResourceUri.IsAccountId(targetAccount))
            throw new AccessDeniedException();
        var account = targetAccount ?? user.Account;
        return new(
            user.Id,
            account,
            () => ResolveGrants(token, account),
            string.Equals(account, user.Account, StringComparison.Ordinal)
        );
    }

    public AccessPrincipal AuthenticateMediaTicket(string userId, string account, string requiredReadUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (!ResourceUri.IsAccountId(account))
            throw new AccessDeniedException();
        var canonicalUri = ResourceUri.Canonical(requiredReadUri);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: true);
        string ownerAccount;
        using (var lookup = connection.CreateCommand())
        {
            lookup.Transaction = transaction;
            lookup.CommandText = "SELECT account FROM _sys_access_users WHERE id = $id";
            lookup.AddValue("$id", userId);
            ownerAccount = lookup.ExecuteScalar() as string ?? throw new AccessRequiredException();
        }
        var grants = ReadGrants(connection, transaction, new(userId, ownerAccount), account);
        var live = new AccessPrincipal(
            userId,
            account,
            () => grants,
            string.Equals(account, ownerAccount, StringComparison.Ordinal)
        );
        if (!live.Allows(canonicalUri, AccessMode.Read))
            throw new AccessDeniedException();
        return new(userId, account, () => [new(canonicalUri, AccessMode.Read)], OwnsAccount: false);
    }

    public WorkspaceIdentity Inspect(string token, string? targetAccount = null)
    {
        var principal = Authenticate(token, targetAccount);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.name, s.expires FROM _sys_access_sessions s JOIN _sys_access_users u ON s.user_id = u.id
            WHERE s.digest = $digest
            """;
        command.AddValue(DigestParameter, Digest(token));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new AccessRequiredException();
        var username = reader.GetString(0);
        var expires = DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(1));
        return new(
            username,
            principal.Account,
            expires,
            principal
                .Grants()
                .Select(grant => new WorkspaceGrant(
                    grant.Uri,
                    grant.Mode.HasFlag(AccessMode.Read),
                    grant.Mode.HasFlag(AccessMode.Write)
                ))
                .ToArray(),
            principal.OwnsAccount
        );
    }

    private List<UriGrant> ResolveGrants(string token, string account)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: true);
        var user = SessionUser(connection, transaction, token);
        return ReadGrants(connection, transaction, user, account);
    }

    public (string User, string Account) CreateUser(AccessPrincipal actor, string name, string password)
    {
        var created = CreateUserRecord(actor, name, password);
        return (created.UserId, created.Account);
    }

    public ManagedUserRecord CreateUserRecord(AccessPrincipal actor, string name, string password)
    {
        if (!actor.Allows(UsersUri, AccessMode.Write))
            throw new AccessDeniedException();
        var trimmed = name.Trim();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var user = InsertUser(connection, transaction, trimmed, password);
        transaction.Commit();
        return new(user.Id, trimmed, user.Account);
    }

    public void SetDeviceOwner(AccessPrincipal actor, string device, string username) =>
        _ = AssignDeviceOwnerRecord(actor, device, username);

    public ManagedDeviceRecord AssignDeviceOwnerRecord(AccessPrincipal actor, string device, string username)
    {
        if (!actor.Allows(DevicesUri, AccessMode.Write))
            throw new AccessDeniedException();
        var trimmedDevice = device.Trim();
        var trimmedUser = username.Trim();
        _ = ResourceUri.DeviceJobs(trimmedDevice);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var owner = GetUserSummary(connection, transaction, trimmedUser);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO _sys_access_devices(id, owner) VALUES ($device, $user)
            ON CONFLICT(id) DO UPDATE SET owner = excluded.owner
            """;
        command.AddValue("$device", trimmedDevice);
        command.AddValue(UserParameter, owner.UserId);
        command.ExecuteNonQuery();
        transaction.Commit();
        return new(trimmedDevice, owner.Username, owner.Account);
    }

    public void SetGrant(AccessPrincipal actor, string username, string uri, AccessMode mode)
    {
        var canonical = ResourceUri.Canonical(uri);
        if (!TryResolveGrantControlUri(canonical, out var control, out _))
            throw new AccessDeniedException();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        if (!actor.Allows(control, AccessMode.Write))
            throw new AccessDeniedException();
        var principal = GetUserId(connection, transaction, username.Trim());
        WriteGrant(connection, transaction, principal, canonical, mode);
        transaction.Commit();
    }

    public AccessManagementSnapshot InspectManagement(AccessPrincipal actor)
    {
        var canManageUsers = actor.Allows(UsersUri, AccessMode.Write);
        var canManageDevices = actor.Allows(DevicesUri, AccessMode.Write);
        var canManageAccountGrants = actor.Allows(ResourceUri.AccountGrants(actor.Account), AccessMode.Write);
        using var connection = database.Open();
        var users = canManageUsers ? ReadUsers(connection) : [];
        var devices = ReadDevices(connection, canManageDevices ? null : actor.User);
        var ownedDevices = devices
            .Where(item => actor.Allows(ResourceUri.DeviceGrants(item.Device), AccessMode.Write))
            .Select(item => item.Device)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var issuedGrants = ReadControllableGrants(connection, actor);
        return new(
            AccessEnabled: true,
            CanManageUsers: canManageUsers,
            CanManageDevices: canManageDevices,
            CanManageAccountGrants: canManageAccountGrants,
            OwnedDevices: ownedDevices,
            Users: users,
            Devices: devices,
            IssuedGrants: issuedGrants
        );
    }

    public void RevokeSession(string token)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM _sys_access_sessions WHERE digest = $digest";
        command.AddValue(DigestParameter, Digest(token));
        command.ExecuteNonQuery();
    }

    private Session SessionUser(SqliteConnection connection, SqliteTransaction? transaction, string token)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT u.id, u.account FROM _sys_access_sessions s JOIN _sys_access_users u ON s.user_id = u.id
            WHERE s.digest = $digest AND expires > $now
            """;
        command.AddValue(DigestParameter, Digest(token));
        command.AddValue("$now", clock.GetUtcNow().ToUnixTimeSeconds());
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new AccessRequiredException();
        return new(reader.GetString(0), reader.GetString(1));
    }

    private static List<UriGrant> ReadGrants(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Session user,
        string account
    )
    {
        var grants = new List<UriGrant> { new(ResourceUri.AccountGrants(user.Account), AccessMode.Write) };
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT uri, mode FROM _sys_access_grants WHERE principal = $user";
        command.AddValue(UserParameter, user.Id);
        using (var result = command.ExecuteReader())
            while (result.Read())
            {
                var uri = result.GetString(0);
                if (
                    ResourceUri.Segments(uri) is not [_, "accounts", var owner, ..]
                    || string.Equals(owner, account, StringComparison.Ordinal)
                )
                    grants.Add(new(uri, (AccessMode)result.GetInt64(1)));
            }
        command.CommandText = "SELECT id FROM _sys_access_devices WHERE owner = $user";
        using var devices = command.ExecuteReader();
        while (devices.Read())
        {
            var device = devices.GetString(0);
            grants.Add(new(ResourceUri.DeviceJobs(device), AccessMode.Read | AccessMode.Write));
            grants.Add(new(ResourceUri.DeviceGrants(device), AccessMode.Write));
        }
        return grants;
    }

    private User InsertUser(SqliteConnection connection, SqliteTransaction transaction, string name, string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrEmpty(password);
        using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT EXISTS (SELECT 1 FROM _sys_access_users WHERE name = $name)";
            exists.AddValue(NameParameter, name);
            if ((long)exists.ExecuteScalar()! != 0)
                throw new InvalidOperationException($"User '{name}' already exists.");
        }
        var id = Guid.NewGuid().ToString("N");
        var user = new User(id, Guid.NewGuid().ToString("N"), passwords.HashPassword(id, password));
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO _sys_access_users VALUES ($id, $account, $name, $password)";
        command.AddValue("$id", user.Id);
        command.AddValue("$account", user.Account);
        command.AddValue(NameParameter, name);
        command.AddValue("$password", user.PasswordHash);
        command.ExecuteNonQuery();
        return user;
    }

    private static void WriteGrant(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string user,
        string uri,
        AccessMode mode
    )
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (mode == AccessMode.None)
            command.CommandText = "DELETE FROM _sys_access_grants WHERE principal = $user AND uri = $uri";
        else
            command.CommandText = """
                INSERT INTO _sys_access_grants VALUES ($user, $uri, $mode)
                ON CONFLICT(principal, uri) DO UPDATE SET mode = excluded.mode
                """;
        command.AddValue(UserParameter, user);
        command.AddValue("$uri", uri);
        command.AddValue("$mode", (int)mode);
        command.ExecuteNonQuery();
    }

    private static string GetUserId(SqliteConnection connection, SqliteTransaction transaction, string username) =>
        GetUserSummary(connection, transaction, username).UserId;

    private static ManagedUserRecord GetUserSummary(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string username
    )
    {
        using var target = connection.CreateCommand();
        target.Transaction = transaction;
        target.CommandText = "SELECT id, name, account FROM _sys_access_users WHERE name = $name";
        target.AddValue(NameParameter, username);
        using var reader = target.ExecuteReader();
        return reader.Read()
            ? new(
                reader.GetString(reader.GetOrdinal(IdColumn)),
                reader.GetString(reader.GetOrdinal(NameColumn)),
                reader.GetString(reader.GetOrdinal(AccountColumn))
            )
            : throw new KeyNotFoundException("The user does not exist.");
    }

    private static ManagedUserRecord[] ReadUsers(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, account FROM _sys_access_users ORDER BY name";
        using var reader = command.ExecuteReader();
        var users = new List<ManagedUserRecord>();
        var idColumn = reader.GetOrdinal(IdColumn);
        var nameColumn = reader.GetOrdinal(NameColumn);
        var accountColumn = reader.GetOrdinal(AccountColumn);
        while (reader.Read())
            users.Add(new(reader.GetString(idColumn), reader.GetString(nameColumn), reader.GetString(accountColumn)));
        return users.ToArray();
    }

    private static ManagedDeviceRecord[] ReadDevices(SqliteConnection connection, string? ownerUserId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT d.id, u.name, u.account
            FROM _sys_access_devices d
            JOIN _sys_access_users u ON d.owner = u.id
            WHERE ($owner IS NULL OR d.owner = $owner)
            ORDER BY d.id
            """;
        command.AddValue("$owner", ownerUserId);
        using var reader = command.ExecuteReader();
        var devices = new List<ManagedDeviceRecord>();
        var idColumn = reader.GetOrdinal(IdColumn);
        var nameColumn = reader.GetOrdinal(NameColumn);
        var accountColumn = reader.GetOrdinal(AccountColumn);
        while (reader.Read())
            devices.Add(new(reader.GetString(idColumn), reader.GetString(nameColumn), reader.GetString(accountColumn)));
        return devices.ToArray();
    }

    private static IssuedGrantRecord[] ReadControllableGrants(SqliteConnection connection, AccessPrincipal actor)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.name, g.uri, g.mode
            FROM _sys_access_grants g
            JOIN _sys_access_users u ON g.principal = u.id
            ORDER BY g.uri, u.name
            """;
        using var reader = command.ExecuteReader();
        var results = new List<IssuedGrantRecord>();
        var nameColumn = reader.GetOrdinal(NameColumn);
        var uriColumn = reader.GetOrdinal("uri");
        var modeColumn = reader.GetOrdinal("mode");
        while (reader.Read())
        {
            var username = reader.GetString(nameColumn);
            var uri = reader.GetString(uriColumn);
            var mode = (AccessMode)reader.GetInt64(modeColumn);
            if (!TryResolveGrantControlUri(uri, out var controlUri, out var scopedAccount))
                continue;
            if (scopedAccount is not null && !string.Equals(scopedAccount, actor.Account, StringComparison.Ordinal))
                continue;
            if (!actor.Allows(controlUri, AccessMode.Write))
                continue;
            results.Add(new(username, uri, mode.HasFlag(AccessMode.Read), mode.HasFlag(AccessMode.Write)));
        }
        return results.ToArray();
    }

    private static bool TryResolveGrantControlUri(string uri, out string controlUri, out string? scopedAccount)
    {
        scopedAccount = null;
        string[] segments;
        try
        {
            segments = ResourceUri.Segments(uri);
        }
        catch (ArgumentException)
        {
            controlUri = string.Empty;
            return false;
        }
        switch (segments)
        {
            case [not "core", "accounts", var account, ..] when ResourceUri.IsAccountId(account):
                controlUri = ResourceUri.AccountGrants(account);
                scopedAccount = account;
                return true;
            case ["core", "devices", var device, "jobs"]:
                controlUri = ResourceUri.DeviceGrants(device);
                return true;
            default:
                controlUri = string.Empty;
                return false;
        }
    }

    private static string Digest(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private sealed record User(string Id, string Account, string PasswordHash);

    private sealed record Session(string Id, string Account);
}
