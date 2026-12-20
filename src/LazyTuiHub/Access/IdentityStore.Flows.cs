using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Access;

internal sealed partial class IdentityStore
{
    private const int DefaultFlowLimit = 100;
    private const int MaxFlowLimit = 500;

    public static string FormatFlowStatus(AuthorizationFlowStatus status) => AccessFormat.FormatFlowStatus(status);

    public static AuthorizationFlowStatus ParseFlowStatus(string raw) => AccessFormat.ParseFlowStatus(raw);

    public static AuthorizationDecisionAction ParseDecisionAction(string raw) => AccessFormat.ParseDecisionAction(raw);

    public void InsertAuthorizationFlow(
        AuthorizationFlowRecord record,
        Action<SqliteConnection, SqliteTransaction>? onInsert = null
    )
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        InsertAuthorizationFlow(connection, transaction, record);
        onInsert?.Invoke(connection, transaction);
        transaction.Commit();
    }

    public AuthorizationFlowRecord? FindAuthorizationFlow(string flowId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, status, uri, mode, is_deny, requester_principal_id, requester_display_name,
                   target_subject, subject_kind, reason, resolution_note, external_url,
                   created_at, updated_at, resolved_at, resolved_by
            FROM _sys_access_auth_flows
            WHERE id = $id
            """;
        cmd.AddValue(IdParam, flowId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadAuthorizationFlow(reader) : null;
    }

    public IReadOnlyList<AuthorizationFlowRecord> ListAuthorizationFlows(
        AuthorizationFlowStatus? status,
        string? uriPrefix,
        int limit
    )
    {
        var clamped = limit <= 0 ? DefaultFlowLimit : Math.Min(limit, MaxFlowLimit);
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, status, uri, mode, is_deny, requester_principal_id, requester_display_name,
                   target_subject, subject_kind, reason, resolution_note, external_url,
                   created_at, updated_at, resolved_at, resolved_by
            FROM _sys_access_auth_flows
            WHERE ($status IS NULL OR status = $status)
            ORDER BY updated_at DESC, id DESC
            LIMIT $limit
            """;
        cmd.AddValue("$status", status is { } s ? FormatFlowStatus(s) : DBNull.Value);
        cmd.AddValue("$limit", clamped);

        var items = new List<AuthorizationFlowRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var flow = ReadAuthorizationFlow(reader);
            if (!string.IsNullOrEmpty(uriPrefix) && !ResourceUri.Covers(uriPrefix, flow.ResourceUri))
                continue;
            items.Add(flow);
        }
        return items;
    }

    public AuthorizationFlowRecord ResolveAuthorizationFlow(
        string flowId,
        AuthorizationFlowStatus nextStatus,
        string? resolutionNote,
        string resolvedBy,
        DateTimeOffset now,
        Action<SqliteConnection, SqliteTransaction, AuthorizationFlowRecord>? onResolve = null
    )
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        AuthorizationFlowRecord? existing;
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = """
                SELECT id, status, uri, mode, is_deny, requester_principal_id, requester_display_name,
                       target_subject, subject_kind, reason, resolution_note, external_url,
                       created_at, updated_at, resolved_at, resolved_by
                FROM _sys_access_auth_flows
                WHERE id = $id
                """;
            read.AddValue(IdParam, flowId);
            using var reader = read.ExecuteReader();
            existing = reader.Read() ? ReadAuthorizationFlow(reader) : null;
        }

        if (existing is null)
            throw new KeyNotFoundException($"Authorization flow '{flowId}' was not found.");
        if (existing.Status != AuthorizationFlowStatus.Pending)
            throw new InvalidOperationException($"Authorization flow '{flowId}' is already {existing.Status}.");

        var unix = now.ToUnixTimeSeconds();
        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE _sys_access_auth_flows
                SET status = $status,
                    resolution_note = $note,
                    updated_at = $now,
                    resolved_at = $now,
                    resolved_by = $by
                WHERE id = $id
                """;
            update.AddValue("$status", FormatFlowStatus(nextStatus));
            update.AddValue("$note", (object?)resolutionNote ?? DBNull.Value);
            update.AddValue(NowParam, unix);
            update.AddValue("$by", resolvedBy);
            update.AddValue(IdParam, flowId);
            update.ExecuteNonQuery();
        }

        var updated = existing with
        {
            Status = nextStatus,
            ResolutionNote = resolutionNote,
            UpdatedAt = DateTimeOffset.FromUnixTimeSeconds(unix),
            ResolvedAt = DateTimeOffset.FromUnixTimeSeconds(unix),
            ResolvedBy = resolvedBy,
        };
        onResolve?.Invoke(connection, transaction, updated);
        transaction.Commit();
        return updated;
    }

    private static void InsertAuthorizationFlow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        AuthorizationFlowRecord record
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO _sys_access_auth_flows(
                id, status, uri, mode, is_deny, requester_principal_id, requester_display_name,
                target_subject, subject_kind, reason, resolution_note, external_url,
                created_at, updated_at, resolved_at, resolved_by
            )
            VALUES (
                $id, $status, $uri, $mode, $isDeny, $requesterId, $requesterName,
                $target, $kind, $reason, $note, $externalUrl,
                $createdAt, $updatedAt, $resolvedAt, $resolvedBy
            )
            """;
        cmd.AddValues(
            (IdParam, record.Id),
            ("$status", FormatFlowStatus(record.Status)),
            ("$uri", record.ResourceUri),
            ("$mode", (long)record.Mode),
            ("$isDeny", record.IsDeny ? 1L : 0L),
            ("$requesterId", record.RequesterPrincipalId),
            ("$requesterName", record.RequesterDisplayName),
            ("$target", record.TargetSubject),
            ("$kind", record.SubjectKind),
            ("$reason", (object?)record.Reason ?? DBNull.Value),
            ("$note", (object?)record.ResolutionNote ?? DBNull.Value),
            ("$externalUrl", (object?)record.ExternalUrl ?? DBNull.Value),
            ("$createdAt", record.CreatedAt.ToUnixTimeSeconds()),
            ("$updatedAt", record.UpdatedAt.ToUnixTimeSeconds()),
            ("$resolvedAt", record.ResolvedAt is { } r ? r.ToUnixTimeSeconds() : DBNull.Value),
            ("$resolvedBy", (object?)record.ResolvedBy ?? DBNull.Value)
        );
        cmd.ExecuteNonQuery();
    }

    private static AuthorizationFlowRecord ReadAuthorizationFlow(SqliteDataReader reader)
    {
        var reasonCol = reader.GetOrdinal("reason");
        var noteCol = reader.GetOrdinal("resolution_note");
        var extCol = reader.GetOrdinal("external_url");
        var resolvedAtCol = reader.GetOrdinal("resolved_at");
        var resolvedByCol = reader.GetOrdinal("resolved_by");
        return new(
            reader.GetString(reader.GetOrdinal("id")),
            ParseFlowStatus(reader.GetString(reader.GetOrdinal("status"))),
            reader.GetString(reader.GetOrdinal("uri")),
            (AccessMode)reader.GetInt64(reader.GetOrdinal("mode")),
            reader.GetInt64(reader.GetOrdinal("is_deny")) != 0,
            reader.GetString(reader.GetOrdinal("requester_principal_id")),
            reader.GetString(reader.GetOrdinal("requester_display_name")),
            reader.GetString(reader.GetOrdinal("target_subject")),
            reader.GetString(reader.GetOrdinal("subject_kind")),
            reader.IsDBNull(reasonCol) ? null : reader.GetString(reasonCol),
            reader.IsDBNull(noteCol) ? null : reader.GetString(noteCol),
            reader.IsDBNull(extCol) ? null : reader.GetString(extCol),
            DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(reader.GetOrdinal("created_at"))),
            DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(reader.GetOrdinal("updated_at"))),
            reader.IsDBNull(resolvedAtCol) ? null : DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(resolvedAtCol)),
            reader.IsDBNull(resolvedByCol) ? null : reader.GetString(resolvedByCol)
        );
    }
}
