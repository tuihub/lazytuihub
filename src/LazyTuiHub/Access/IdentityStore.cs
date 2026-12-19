using System.Security.Cryptography;
using System.Text;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Access;

internal sealed class IdentityStore(SqliteDatabase database)
{
    public const string PrincipalSubjectKind = "principal";
    public const string GroupSubjectKind = "group";

    private const string IdParam = "$id";
    private const string NameParam = "$name";
    private const string DigestParam = "$digest";
    private const string OwnerParam = "$owner";
    private const string NowParam = "$now";

    public SqliteConnection Open() => database.Open();

    public static string Digest(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static string FormatMode(AccessMode mode)
    {
        if (mode == AccessMode.All)
            return "all";
        if (mode == AccessMode.ReadWrite)
            return "read-write";
        if (mode == AccessMode.Read)
            return "read";
        if (mode == AccessMode.Write)
            return "write";
        if (mode == AccessMode.Manage)
            return "manage";
        if (mode == AccessMode.None)
            return "none";
        var parts = new List<string>(capacity: 3);
        if (mode.HasFlag(AccessMode.Read))
            parts.Add("read");
        if (mode.HasFlag(AccessMode.Write))
            parts.Add("write");
        if (mode.HasFlag(AccessMode.Manage))
            parts.Add("manage");
        return string.Join('-', parts);
    }

    public static AccessMode ParseMode(string raw) =>
        raw.Trim().ToUpperInvariant() switch
        {
            "READ" => AccessMode.Read,
            "WRITE" => AccessMode.Write,
            "READ-WRITE" or "READWRITE" => AccessMode.ReadWrite,
            "MANAGE" => AccessMode.Manage,
            "ALL" => AccessMode.All,
            "NONE" => AccessMode.None,
            _ => throw new ArgumentException("Choose read, write, read-write, manage, all, or none.", nameof(raw)),
        };

    public bool HasAnyPasswordUsers()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT EXISTS (SELECT 1 FROM _sys_access_passwords)";
        return (long)cmd.ExecuteScalar()! != 0;
    }

    public StoredPrincipal? FindPrincipalById(string principalId)
    {
        using var connection = database.Open();
        return FindPrincipalById(connection, null, principalId);
    }

    public static StoredPrincipal? FindPrincipalById(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string principalId
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT id, kind, name, display_name, default_space, created_at
            FROM _sys_access_principals
            WHERE id = $id
            """;
        cmd.AddValue(IdParam, principalId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadPrincipal(reader) : null;
    }

    public static StoredPrincipal? FindPrincipalByName(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string name
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT id, kind, name, display_name, default_space, created_at
            FROM _sys_access_principals
            WHERE name = $name
            """;
        cmd.AddValue(NameParam, name);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadPrincipal(reader) : null;
    }

    public IReadOnlyList<StoredPrincipal> ListPrincipals()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, kind, name, display_name, default_space, created_at
            FROM _sys_access_principals
            ORDER BY name
            """;
        using var reader = cmd.ExecuteReader();
        var list = new List<StoredPrincipal>();
        while (reader.Read())
            list.Add(ReadPrincipal(reader));
        return list;
    }

    public static StoredPrincipal InsertPrincipalWithSpace(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string name,
        string displayName,
        PrincipalKind kind,
        bool adoptUnownedLocalSpace,
        long nowUnix
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmedName = name.Trim();
        var trimmedDisplay = string.IsNullOrWhiteSpace(displayName) ? trimmedName : displayName.Trim();
        if (FindPrincipalByName(connection, transaction, trimmedName) is not null)
            throw new InvalidOperationException($"User '{trimmedName}' already exists.");

        var id = Guid.NewGuid().ToString("N");
        var defaultSpace = TryAdoptUnownedLocalSpace(connection, transaction, id, adoptUnownedLocalSpace)
            ? ResourceAccess.LocalSpace
            : Guid.NewGuid().ToString("N");

        using (var insertPrincipal = connection.CreateCommand())
        {
            insertPrincipal.Transaction = transaction;
            insertPrincipal.CommandText = """
                INSERT INTO _sys_access_principals(id, kind, name, display_name, default_space, created_at)
                VALUES ($id, $kind, $name, $display, $space, $now)
                """;
            insertPrincipal.AddValue(IdParam, id);
            insertPrincipal.AddValue("$kind", FormatKind(kind));
            insertPrincipal.AddValue(NameParam, trimmedName);
            insertPrincipal.AddValue("$display", trimmedDisplay);
            insertPrincipal.AddValue("$space", defaultSpace);
            insertPrincipal.AddValue(NowParam, nowUnix);
            insertPrincipal.ExecuteNonQuery();
        }

        if (!string.Equals(defaultSpace, ResourceAccess.LocalSpace, StringComparison.Ordinal))
            InsertSpaceRow(connection, transaction, defaultSpace, trimmedDisplay, id, nowUnix);

        return new(id, kind, trimmedName, trimmedDisplay, defaultSpace, nowUnix);
    }

    public StoredPrincipal UpsertExternalPrincipal(
        string name,
        string displayName,
        bool adoptUnownedLocalSpace,
        bool grantAdminControl,
        long nowUnix
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmedName = name.Trim();
        var trimmedDisplay = string.IsNullOrWhiteSpace(displayName) ? trimmedName : displayName.Trim();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var existing = FindPrincipalByName(connection, transaction, trimmedName);
        if (existing is not null)
        {
            if (!string.Equals(existing.DisplayName, trimmedDisplay, StringComparison.Ordinal))
            {
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = "UPDATE _sys_access_principals SET display_name = $display WHERE id = $id";
                update.AddValue("$display", trimmedDisplay);
                update.AddValue(IdParam, existing.Id);
                update.ExecuteNonQuery();
                existing = existing with { DisplayName = trimmedDisplay };
            }
            transaction.Commit();
            return existing;
        }

        var created = InsertPrincipalWithSpace(
            connection,
            transaction,
            trimmedName,
            trimmedDisplay,
            PrincipalKind.User,
            adoptUnownedLocalSpace,
            nowUnix
        );
        if (grantAdminControl)
            WriteAdminSystemRules(connection, transaction, created.Id);
        transaction.Commit();
        return created;
    }

    public static void WriteAdminSystemRules(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string principalId
    )
    {
        string[] adminUris =
        [
            ResourceUri.SystemControl("users"),
            ResourceUri.SystemControl("spaces"),
            ResourceUri.SystemControl("devices"),
            ResourceUri.SystemControl("operations"),
        ];
        foreach (var uri in adminUris)
            WritePolicyRule(
                connection,
                transaction,
                PrincipalSubjectKind,
                principalId,
                uri,
                AccessMode.All,
                AccessMode.None
            );
    }

    public StoredSpace? FindSpace(string spaceId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, display_name, owner_principal, created_at FROM _sys_access_spaces WHERE id = $id";
        cmd.AddValue(IdParam, spaceId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadSpace(reader) : null;
    }

    public IReadOnlyList<StoredSpace> ListSpaces()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, display_name, owner_principal, created_at
            FROM _sys_access_spaces
            ORDER BY CASE WHEN id = 'local' THEN 0 ELSE 1 END, created_at, id
            """;
        using var reader = cmd.ExecuteReader();
        var list = new List<StoredSpace>();
        while (reader.Read())
            list.Add(ReadSpace(reader));
        return list;
    }

    public StoredSpace CreateSpace(
        string spaceId,
        string displayName,
        string? ownerPrincipal,
        long nowUnix,
        string? initialManagerPrincipalId = null
    )
    {
        var validated = ResourceUri.ValidateSpaceId(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        var trimmedDisplay = displayName.Trim();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT EXISTS (SELECT 1 FROM _sys_access_spaces WHERE id = $id)";
            exists.AddValue(IdParam, validated);
            if ((long)exists.ExecuteScalar()! != 0)
                throw new InvalidOperationException($"Workspace space '{validated}' already exists.");
        }
        InsertSpaceRow(connection, transaction, validated, trimmedDisplay, ownerPrincipal, nowUnix);
        if (!string.IsNullOrEmpty(initialManagerPrincipalId))
        {
            WritePolicyRule(
                connection,
                transaction,
                PrincipalSubjectKind,
                initialManagerPrincipalId,
                ResourceUri.SpaceRoot(validated),
                AccessMode.All,
                AccessMode.None
            );
        }
        transaction.Commit();
        return new(validated, trimmedDisplay, ownerPrincipal, nowUnix);
    }

    public (StoredPrincipal Principal, string PasswordHash)? FindPasswordRecord(string username)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p.id, p.kind, p.name, p.display_name, p.default_space, p.created_at, pw.password_hash
            FROM _sys_access_principals p
            JOIN _sys_access_passwords pw ON pw.principal_id = p.id
            WHERE p.name = $name
            """;
        cmd.AddValue(NameParam, username);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;
        return (ReadPrincipal(reader), reader.GetString(reader.GetOrdinal("password_hash")));
    }

    public static void SavePasswordHash(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string principalId,
        string hash
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO _sys_access_passwords(principal_id, password_hash)
            VALUES ($id, $hash)
            ON CONFLICT(principal_id) DO UPDATE SET password_hash = excluded.password_hash
            """;
        cmd.AddValue(IdParam, principalId);
        cmd.AddValue("$hash", hash);
        cmd.ExecuteNonQuery();
    }

    public void SaveSession(string token, string principalId, long expiresUnix, long nowUnix)
    {
        using var connection = database.Open();
        using (var prune = connection.CreateCommand())
        {
            prune.CommandText = "DELETE FROM _sys_access_sessions WHERE expires <= $now";
            prune.AddValue(NowParam, nowUnix);
            prune.ExecuteNonQuery();
        }
        using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO _sys_access_sessions(digest, user_id, expires) VALUES ($digest, $user, $exp)";
        insert.AddValue(DigestParam, Digest(token));
        insert.AddValue("$user", principalId);
        insert.AddValue("$exp", expiresUnix);
        insert.ExecuteNonQuery();
    }

    public (StoredPrincipal Principal, DateTimeOffset Expires)? FindActiveSession(string token, long nowUnix)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p.id, p.kind, p.name, p.display_name, p.default_space, p.created_at, s.expires
            FROM _sys_access_sessions s
            JOIN _sys_access_principals p ON p.id = s.user_id
            WHERE s.digest = $digest AND s.expires > $now
            """;
        cmd.AddValue(DigestParam, Digest(token));
        cmd.AddValue(NowParam, nowUnix);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;
        var expiresCol = reader.GetOrdinal("expires");
        return (ReadPrincipal(reader), DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(expiresCol)));
    }

    public void DeleteSession(string token)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM _sys_access_sessions WHERE digest = $digest";
        cmd.AddValue(DigestParam, Digest(token));
        cmd.ExecuteNonQuery();
    }

    public StoredApiKey InsertApiKey(
        string id,
        string displayName,
        string rawToken,
        string principalId,
        string principalName,
        AccessMode maxMode,
        string? scopedSpace,
        long? expiresUnix,
        long nowUnix
    )
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO _sys_access_api_keys(id, name, digest, principal_id, max_mode, scoped_space, expires, created_at)
            VALUES ($id, $name, $digest, $principal, $maxMode, $scopedSpace, $expires, $now)
            """;
        cmd.AddValue(IdParam, id);
        cmd.AddValue(NameParam, displayName);
        cmd.AddValue(DigestParam, Digest(rawToken));
        cmd.AddValue("$principal", principalId);
        cmd.AddValue("$maxMode", (int)maxMode);
        cmd.AddValue("$scopedSpace", (object?)scopedSpace ?? DBNull.Value);
        cmd.AddValue("$expires", expiresUnix.HasValue ? expiresUnix.Value : DBNull.Value);
        cmd.AddValue(NowParam, nowUnix);
        cmd.ExecuteNonQuery();
        return new(id, displayName, principalId, principalName, maxMode, scopedSpace, expiresUnix, nowUnix);
    }

    public (StoredPrincipal Principal, StoredApiKey Key)? FindActiveApiKey(string rawToken, long nowUnix)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p.id, p.kind, p.name, p.display_name, p.default_space, p.created_at,
                   k.id AS key_id, k.name AS key_name, k.max_mode, k.scoped_space,
                   k.expires AS key_expires, k.created_at AS key_created_at
            FROM _sys_access_api_keys k
            JOIN _sys_access_principals p ON p.id = k.principal_id
            WHERE k.digest = $digest AND (k.expires IS NULL OR k.expires > $now)
            """;
        cmd.AddValue(DigestParam, Digest(rawToken));
        cmd.AddValue(NowParam, nowUnix);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;
        var principal = ReadPrincipal(reader);
        var scopedCol = reader.GetOrdinal("scoped_space");
        var expCol = reader.GetOrdinal("key_expires");
        var key = new StoredApiKey(
            reader.GetString(reader.GetOrdinal("key_id")),
            reader.GetString(reader.GetOrdinal("key_name")),
            principal.Id,
            principal.Name,
            (AccessMode)reader.GetInt64(reader.GetOrdinal("max_mode")),
            reader.IsDBNull(scopedCol) ? null : reader.GetString(scopedCol),
            reader.IsDBNull(expCol) ? null : reader.GetInt64(expCol),
            reader.GetInt64(reader.GetOrdinal("key_created_at"))
        );
        return (principal, key);
    }

    public IReadOnlyList<StoredApiKey> ListApiKeys(string? filterPrincipalId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT k.id, k.name, k.principal_id, p.name AS principal_name, k.max_mode, k.scoped_space, k.expires, k.created_at
            FROM _sys_access_api_keys k
            JOIN _sys_access_principals p ON p.id = k.principal_id
            WHERE ($principal IS NULL OR k.principal_id = $principal)
            ORDER BY k.created_at DESC, k.id
            """;
        cmd.AddValue("$principal", (object?)filterPrincipalId ?? DBNull.Value);
        using var reader = cmd.ExecuteReader();
        var list = new List<StoredApiKey>();
        var idCol = reader.GetOrdinal("id");
        var nameCol = reader.GetOrdinal("name");
        var principalIdCol = reader.GetOrdinal("principal_id");
        var principalNameCol = reader.GetOrdinal("principal_name");
        var maxModeCol = reader.GetOrdinal("max_mode");
        var scopedCol = reader.GetOrdinal("scoped_space");
        var expCol = reader.GetOrdinal("expires");
        var createdCol = reader.GetOrdinal("created_at");
        while (reader.Read())
        {
            list.Add(
                new(
                    reader.GetString(idCol),
                    reader.GetString(nameCol),
                    reader.GetString(principalIdCol),
                    reader.GetString(principalNameCol),
                    (AccessMode)reader.GetInt64(maxModeCol),
                    reader.IsDBNull(scopedCol) ? null : reader.GetString(scopedCol),
                    reader.IsDBNull(expCol) ? null : reader.GetInt64(expCol),
                    reader.GetInt64(createdCol)
                )
            );
        }
        return list;
    }

    public bool DeleteApiKey(string keyId, string? requiredOwnerPrincipalId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            DELETE FROM _sys_access_api_keys
            WHERE id = $id AND ($owner IS NULL OR principal_id = $owner)
            """;
        cmd.AddValue(IdParam, keyId);
        cmd.AddValue(OwnerParam, (object?)requiredOwnerPrincipalId ?? DBNull.Value);
        return cmd.ExecuteNonQuery() > 0;
    }

    public IReadOnlyList<string> ListOwnedDevices(string principalId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id FROM _sys_access_devices WHERE owner = $owner ORDER BY id";
        cmd.AddValue(OwnerParam, principalId);
        using var reader = cmd.ExecuteReader();
        var list = new List<string>();
        while (reader.Read())
            list.Add(reader.GetString(0));
        return list;
    }

    public IReadOnlyList<StoredPolicyRule> ListRulesForSubjects(
        string subjectKind,
        IReadOnlyCollection<string> subjectIds
    )
    {
        if (subjectIds.Count == 0)
            return [];
        using var connection = database.Open();
        var rules = new List<StoredPolicyRule>();
        foreach (var subjectId in subjectIds)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT subject_kind, subject_id, uri, allow_mode, deny_mode
                FROM _sys_access_policy_rules
                WHERE subject_kind = $kind AND subject_id = $subject
                ORDER BY uri
                """;
            cmd.AddValue("$kind", subjectKind);
            cmd.AddValue("$subject", subjectId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                rules.Add(ReadPolicyRule(reader));
        }
        return rules;
    }

    public IReadOnlyList<StoredPolicyRule> ListAllPolicyRules()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT subject_kind, subject_id, uri, allow_mode, deny_mode
            FROM _sys_access_policy_rules
            ORDER BY uri, subject_kind, subject_id
            """;
        using var reader = cmd.ExecuteReader();
        var list = new List<StoredPolicyRule>();
        while (reader.Read())
            list.Add(ReadPolicyRule(reader));
        return list;
    }

    public static void WritePolicyRule(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string subjectKind,
        string subjectId,
        string uri,
        AccessMode allowMode,
        AccessMode denyMode
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        if (allowMode == AccessMode.None && denyMode == AccessMode.None)
        {
            cmd.CommandText = """
                DELETE FROM _sys_access_policy_rules
                WHERE subject_kind = $kind AND subject_id = $subject AND uri = $uri
                """;
        }
        else
        {
            cmd.CommandText = """
                INSERT INTO _sys_access_policy_rules(subject_kind, subject_id, uri, allow_mode, deny_mode)
                VALUES ($kind, $subject, $uri, $allow, $deny)
                ON CONFLICT(subject_kind, subject_id, uri)
                DO UPDATE SET allow_mode = excluded.allow_mode, deny_mode = excluded.deny_mode
                """;
        }
        cmd.AddValue("$kind", subjectKind);
        cmd.AddValue("$subject", subjectId);
        cmd.AddValue("$uri", uri);
        cmd.AddValue("$allow", (int)allowMode);
        cmd.AddValue("$deny", (int)denyMode);
        cmd.ExecuteNonQuery();
    }

    private static bool TryAdoptUnownedLocalSpace(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string principalId,
        bool adopt
    )
    {
        if (!adopt)
            return false;
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT owner_principal FROM _sys_access_spaces WHERE id = 'local'";
        var existingOwner = check.ExecuteScalar();
        if (existingOwner is not DBNull and not null)
            return false;

        using var claim = connection.CreateCommand();
        claim.Transaction = transaction;
        claim.CommandText = """
            INSERT INTO _sys_access_spaces(id, display_name, owner_principal, created_at)
            VALUES ('local', 'Local Space', $owner, 0)
            ON CONFLICT(id) DO UPDATE SET owner_principal = $owner WHERE _sys_access_spaces.owner_principal IS NULL
            """;
        claim.AddValue(OwnerParam, principalId);
        return claim.ExecuteNonQuery() > 0;
    }

    private static void InsertSpaceRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string spaceId,
        string displayName,
        string? ownerPrincipal,
        long nowUnix
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO _sys_access_spaces(id, display_name, owner_principal, created_at)
            VALUES ($id, $display, $owner, $now)
            """;
        cmd.AddValue(IdParam, spaceId);
        cmd.AddValue("$display", displayName);
        cmd.AddValue(OwnerParam, (object?)ownerPrincipal ?? DBNull.Value);
        cmd.AddValue(NowParam, nowUnix);
        cmd.ExecuteNonQuery();
    }

    private static StoredPrincipal ReadPrincipal(SqliteDataReader reader) =>
        new(
            reader.GetString(reader.GetOrdinal("id")),
            ParseKind(reader.GetString(reader.GetOrdinal("kind"))),
            reader.GetString(reader.GetOrdinal("name")),
            reader.GetString(reader.GetOrdinal("display_name")),
            reader.GetString(reader.GetOrdinal("default_space")),
            reader.GetInt64(reader.GetOrdinal("created_at"))
        );

    private static StoredSpace ReadSpace(SqliteDataReader reader)
    {
        var ownerCol = reader.GetOrdinal("owner_principal");
        return new(
            reader.GetString(reader.GetOrdinal("id")),
            reader.GetString(reader.GetOrdinal("display_name")),
            reader.IsDBNull(ownerCol) ? null : reader.GetString(ownerCol),
            reader.GetInt64(reader.GetOrdinal("created_at"))
        );
    }

    private static StoredPolicyRule ReadPolicyRule(SqliteDataReader reader) =>
        new(
            reader.GetString(reader.GetOrdinal("subject_kind")),
            reader.GetString(reader.GetOrdinal("subject_id")),
            reader.GetString(reader.GetOrdinal("uri")),
            (AccessMode)reader.GetInt64(reader.GetOrdinal("allow_mode")),
            (AccessMode)reader.GetInt64(reader.GetOrdinal("deny_mode"))
        );

    private static string FormatKind(PrincipalKind kind) =>
        kind switch
        {
            PrincipalKind.Service => "service",
            PrincipalKind.Device => "device",
            PrincipalKind.Guest => "guest",
            _ => "user",
        };

    private static PrincipalKind ParseKind(string value) =>
        value.ToUpperInvariant() switch
        {
            "SERVICE" => PrincipalKind.Service,
            "DEVICE" => PrincipalKind.Device,
            "GUEST" => PrincipalKind.Guest,
            _ => PrincipalKind.User,
        };
}
