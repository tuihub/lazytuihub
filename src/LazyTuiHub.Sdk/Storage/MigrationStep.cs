using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Sdk;

public sealed partial class MigrationStep
{
    public const string CodeChecksum = "code";
    internal const string RepeatablePrefix = "R__";

    [GeneratedRegex(@"\A[A-Za-z0-9._-]{1,128}\z", RegexOptions.NonBacktracking)]
    private static partial Regex MigrationIdPattern();

    private readonly string? sql;
    private readonly Action<SqliteConnection, SqliteTransaction>? action;

    private MigrationStep(string id, string checksum, string? sql, Action<SqliteConnection, SqliteTransaction>? action)
    {
        Id = id;
        Checksum = checksum;
        this.sql = sql;
        this.action = action;
    }

    public string Id { get; }
    public string Checksum { get; }

    public static MigrationStep Sql(string id, string sql)
    {
        ValidateId(id, nameof(id));
        if (string.IsNullOrWhiteSpace(sql))
            throw new ArgumentException("Migration SQL must not be empty.", nameof(sql));
        return new(id, ComputeChecksum(sql), sql, null);
    }

    public static MigrationStep Code(string id, Action<SqliteConnection, SqliteTransaction> apply)
    {
        ValidateId(id, nameof(id));
        ArgumentNullException.ThrowIfNull(apply);
        return new(id, CodeChecksum, null, apply);
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Migration scripts are static DDL/DML registered by trusted host or plugin code."
    )]
    [SuppressMessage(
        "Major Code Smell",
        "S2077:Formatting SQL queries is security-sensitive",
        Justification = "Migration SQL is code-owned schema DDL/DML, not untrusted runtime input."
    )]
    internal void Execute(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (sql is not null)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            command.ExecuteNonQuery();
            return;
        }
        action!(connection, transaction);
    }

    internal static void ValidateId(string id, string paramName)
    {
        if (string.IsNullOrEmpty(id) || !MigrationIdPattern().IsMatch(id))
            throw new ArgumentException(
                $"Migration ID '{id}' must be 1..128 ASCII letters, digits, '.', '_', or '-'.",
                paramName
            );
        if (id.StartsWith(RepeatablePrefix, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(
                $"Migration ID '{id}' cannot start with the reserved repeatable prefix '{RepeatablePrefix}'.",
                paramName
            );
    }

    internal static string ComputeChecksum(string sql)
    {
        var normalized = sql.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}
