using System.Data.Common;
using LazyTuiHub.Dao;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public static class HostMigrations
{
    public static IReadOnlyList<MigrationStep> Steps { get; } =
    [
        MigrationStep.Sql(
            "20261213_01_plugin_catalog",
            """
            CREATE TABLE IF NOT EXISTS _sys_plugin_catalog (
                id TEXT PRIMARY KEY NOT NULL,
                specification TEXT NOT NULL,
                enabled INTEGER NOT NULL,
                settings TEXT NOT NULL,
                declaration TEXT NOT NULL
            );
            """
        ),
        MigrationStep.Sql(
            "20261213_02_access",
            """
            CREATE TABLE IF NOT EXISTS _sys_access_users (
                id TEXT PRIMARY KEY,
                account TEXT NOT NULL UNIQUE,
                name TEXT NOT NULL UNIQUE,
                password_hash TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS _sys_access_devices (
                id TEXT PRIMARY KEY,
                owner TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS _sys_access_sessions (
                digest TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                expires INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS _sys_access_grants (
                principal TEXT NOT NULL,
                uri TEXT NOT NULL,
                mode INTEGER NOT NULL,
                PRIMARY KEY (principal, uri)
            );
            """
        ),
        MigrationStep.Code("20261215_01_identity_spaces", ApplyIdentitySpacesMigration),
        MigrationStep.Sql(
            "20261220_01_authorization_flows",
            """
            CREATE TABLE IF NOT EXISTS _sys_access_auth_flows (
                id TEXT PRIMARY KEY,
                status TEXT NOT NULL,
                uri TEXT NOT NULL,
                mode INTEGER NOT NULL,
                is_deny INTEGER NOT NULL,
                requester_principal_id TEXT NOT NULL,
                requester_display_name TEXT NOT NULL,
                target_subject TEXT NOT NULL,
                subject_kind TEXT NOT NULL,
                reason TEXT,
                resolution_note TEXT,
                external_url TEXT,
                created_at INTEGER NOT NULL,
                updated_at INTEGER NOT NULL,
                resolved_at INTEGER,
                resolved_by TEXT
            );
            CREATE INDEX IF NOT EXISTS ix_sys_access_auth_flows_status_updated
                ON _sys_access_auth_flows (status, updated_at DESC);
            CREATE INDEX IF NOT EXISTS ix_sys_access_auth_flows_requester
                ON _sys_access_auth_flows (requester_principal_id, updated_at DESC);
            """
        ),
    ];

    private static void ApplyIdentitySpacesMigration(DbConnection connection, DbTransaction transaction)
    {
        using (var ddl = connection.CreateCommand())
        {
            ddl.Transaction = transaction;
            ddl.CommandText = """
                CREATE TABLE IF NOT EXISTS _sys_access_principals (
                    id TEXT PRIMARY KEY,
                    kind TEXT NOT NULL,
                    name TEXT NOT NULL UNIQUE,
                    display_name TEXT NOT NULL,
                    default_space TEXT NOT NULL,
                    created_at INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS _sys_access_spaces (
                    id TEXT PRIMARY KEY,
                    display_name TEXT NOT NULL,
                    owner_principal TEXT,
                    created_at INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS _sys_access_passwords (
                    principal_id TEXT PRIMARY KEY,
                    password_hash TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS _sys_access_api_keys (
                    id TEXT PRIMARY KEY,
                    name TEXT NOT NULL,
                    digest TEXT NOT NULL UNIQUE,
                    principal_id TEXT NOT NULL,
                    max_mode INTEGER NOT NULL,
                    scoped_space TEXT,
                    expires INTEGER,
                    created_at INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS _sys_access_policy_rules (
                    subject_kind TEXT NOT NULL,
                    subject_id TEXT NOT NULL,
                    uri TEXT NOT NULL,
                    allow_mode INTEGER NOT NULL,
                    deny_mode INTEGER NOT NULL,
                    PRIMARY KEY (subject_kind, subject_id, uri)
                );
                INSERT INTO _sys_access_spaces(id, display_name, owner_principal, created_at)
                VALUES ('local', 'Local Space', NULL, 0)
                ON CONFLICT(id) DO NOTHING;
                """;
            ddl.ExecuteNonQuery();
        }

        MigrateLegacyUsers(connection, transaction);
        MigrateLegacyGrants(connection, transaction);
    }

    private static void MigrateLegacyUsers(DbConnection connection, DbTransaction transaction)
    {
        var users = new List<(string Id, string Account, string Name, string Hash)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT id, account, name, password_hash FROM _sys_access_users";
            using var reader = read.ExecuteReader();
            var idCol = reader.GetOrdinal("id");
            var accountCol = reader.GetOrdinal("account");
            var nameCol = reader.GetOrdinal("name");
            var hashCol = reader.GetOrdinal("password_hash");
            while (reader.Read())
                users.Add(
                    (
                        reader.GetString(idCol),
                        reader.GetString(accountCol),
                        reader.GetString(nameCol),
                        reader.GetString(hashCol)
                    )
                );
        }
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var (id, account, name, hash) in users)
        {
            using var principal = connection.CreateCommand();
            principal.Transaction = transaction;
            principal.CommandText = """
                INSERT INTO _sys_access_principals(id, kind, name, display_name, default_space, created_at)
                VALUES ($id, 'user', $name, $name, $space, $now)
                ON CONFLICT(id) DO NOTHING
                """;
            principal.AddValue("$id", id);
            principal.AddValue("$name", name);
            principal.AddValue("$space", account);
            principal.AddValue("$now", now);
            principal.ExecuteNonQuery();

            using var space = connection.CreateCommand();
            space.Transaction = transaction;
            space.CommandText = """
                INSERT INTO _sys_access_spaces(id, display_name, owner_principal, created_at)
                VALUES ($space, $displayName, $owner, $now)
                ON CONFLICT(id) DO UPDATE SET owner_principal = COALESCE(_sys_access_spaces.owner_principal, excluded.owner_principal)
                """;
            space.AddValue("$space", account);
            space.AddValue("$displayName", name);
            space.AddValue("$owner", id);
            space.AddValue("$now", now);
            space.ExecuteNonQuery();

            using var pwd = connection.CreateCommand();
            pwd.Transaction = transaction;
            pwd.CommandText = """
                INSERT INTO _sys_access_passwords(principal_id, password_hash)
                VALUES ($id, $hash)
                ON CONFLICT(principal_id) DO NOTHING
                """;
            pwd.AddValue("$id", id);
            pwd.AddValue("$hash", hash);
            pwd.ExecuteNonQuery();
        }
    }

    private static void MigrateLegacyGrants(DbConnection connection, DbTransaction transaction)
    {
        var grants = new List<(string Principal, string Uri, AccessMode Mode)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT principal, uri, mode FROM _sys_access_grants";
            using var reader = read.ExecuteReader();
            var principalCol = reader.GetOrdinal("principal");
            var uriCol = reader.GetOrdinal("uri");
            var modeCol = reader.GetOrdinal("mode");
            while (reader.Read())
                grants.Add(
                    (reader.GetString(principalCol), reader.GetString(uriCol), (AccessMode)reader.GetInt64(modeCol))
                );
        }
        foreach (var (principal, uri, mode) in grants)
        {
            if (!ResourceUri.TryUpgradeLegacyUri(uri, out var canonical, out var implied))
                continue;
            var effective = implied != AccessMode.None ? implied : mode;
            if (effective == AccessMode.None)
                continue;
            using var upsert = connection.CreateCommand();
            upsert.Transaction = transaction;
            upsert.CommandText = """
                INSERT INTO _sys_access_policy_rules(subject_kind, subject_id, uri, allow_mode, deny_mode)
                VALUES ('principal', $principal, $uri, $allow, 0)
                ON CONFLICT(subject_kind, subject_id, uri)
                DO UPDATE SET allow_mode = _sys_access_policy_rules.allow_mode | excluded.allow_mode
                """;
            upsert.AddValue("$principal", principal);
            upsert.AddValue("$uri", canonical);
            upsert.AddValue("$allow", (int)effective);
            upsert.ExecuteNonQuery();
        }
    }

    public static void Apply(SqliteDatabase database, SchemaMigrator migrator)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(migrator);
        migrator.Migrate(Steps);
    }
}
