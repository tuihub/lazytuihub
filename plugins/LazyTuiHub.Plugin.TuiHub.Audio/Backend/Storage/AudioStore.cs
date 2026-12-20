using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed partial class AudioStore(
    PluginSqliteDatabase db,
    ResourceNode spaceNode,
    IEnumerable<IAudioScanner> scanners,
    IEnumerable<IAudioCatalog> catalogs,
    IEnumerable<AudioAccountProvider> accountProviders,
    IServiceProvider services,
    HttpClient http,
    IDataProtectionProvider protection,
    IWorkflowExecutor? workflows = null,
    IPluginAvailability? availability = null,
    IWebEventBroadcaster? broadcaster = null
)
{
    internal const string Collection = "works";
    internal const string OriginsCollection = "origins";
    private const string AccountKey = "$acct";
    private const string WorkKey = "$work";
    private const string TitleCol = "title";
    private const string WorkIdCol = "work_id";

    private readonly ResourceNode worksNode = spaceNode.Child(Collection);
    private readonly ResourceNode originsNode = spaceNode.Child(OriginsCollection);
    private readonly IAudioScanner[] scannerList = scanners.ToArray();
    private readonly IAudioCatalog[] catalogList = catalogs
        .OrderBy(c => c.ProviderId, StringComparer.Ordinal)
        .ToArray();
    private readonly AudioAccountProvider[] accountProviderList = accountProviders
        .OrderBy(p => p.Id, StringComparer.Ordinal)
        .ToArray();

    public IReadOnlyList<IAudioCatalog> Catalogs => catalogList;

    public bool CanEditLibrary => worksNode.Allows(AccessMode.Read | AccessMode.Write);

    public bool CanManageAudioOrigins => originsNode.Allows(AccessMode.Read | AccessMode.Write);

    public bool CanEditWork(string workId) => worksNode.Child(workId).Allows(AccessMode.Read | AccessMode.Write);

    public string ResourceUriForWork(string workId) => worksNode.Child(workId).ResolveUri();

    public AudioInspection InspectLibrary()
    {
        var works = FetchReadableWorks();
        var origins = CanManageAudioOrigins || originsNode.Allows(AccessMode.Read) ? FetchConnections() : [];
        var playlists = FetchPlaylists();

        var categories = works
            .Select(w => w.Category)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var circles = works
            .Select(w => w.Circle)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var actors = works
            .SelectMany(w => w.VoiceActors)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var tags = works
            .SelectMany(w => w.Tags)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new AudioInspection(
            CanEdit: CanEditLibrary,
            CanManageOrigins: CanManageAudioOrigins,
            Scanners: scannerList.Select(s => new AudioScannerSummary(s.Id, s.DisplayName, s.Description)).ToArray(),
            Origins: origins,
            AccountProviders: accountProviderList
                .Select(p => new AudioAccountProviderSummary(
                    p.Id,
                    p.DisplayName,
                    p.SignInPage.ToString(),
                    p.UsesToken,
                    p.CredentialLabel
                ))
                .ToArray(),
            Catalogs: catalogList
                .Select(c => new AudioCatalogSummary(
                    c.ProviderId,
                    c.DisplayName,
                    c.IsAvailable,
                    c.SupportsCodeLookup,
                    c.StatusDetail
                ))
                .ToArray(),
            Playlists: playlists,
            AllCount: works.Length,
            ContinueListeningCount: works.Count(IsInContinueListening),
            LocalCount: works.Count(w => w.HasLocal),
            OnlineCount: works.Count(w => w.HasOnline),
            NeedsMatchCount: works.Count(w => w.NeedsMatch),
            FavoriteCount: works.Count(w => w.Favorite),
            Categories: categories,
            Circles: circles,
            VoiceActors: actors,
            Tags: tags
        );
    }

    public IReadOnlyList<AudioWorkRecord> QueryWorks(AudioQueryFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var scope = string.IsNullOrWhiteSpace(filter.Scope) ? "all" : filter.Scope.Trim().ToLowerInvariant();
        var category = NullIfBlank(filter.Category);
        var circle = NullIfBlank(filter.Circle);
        var voiceActor = NullIfBlank(filter.VoiceActor);
        var tag = NullIfBlank(filter.Tag);
        var originId = NullIfBlank(filter.OriginId);
        var gameId = NullIfBlank(filter.GameId);
        var needle = NullIfBlank(filter.Query);
        var playlistTrackIds = ResolvePlaylistTracks(filter.PlaylistId);

        var filtered = FetchReadableWorks()
            .Where(work =>
                MatchesAudioFilter(
                    work,
                    scope,
                    category,
                    circle,
                    voiceActor,
                    tag,
                    originId,
                    gameId,
                    playlistTrackIds,
                    needle
                )
            );

        var sort = string.IsNullOrWhiteSpace(filter.Sort) ? "recent" : filter.Sort.Trim().ToLowerInvariant();
        return SortWorks(filtered, sort).ToArray();
    }

    public AudioWorkRecord InspectWork(string workId)
    {
        var workNode = worksNode.Child(workId);
        if (!workNode.Allows(AccessMode.Read))
            throw new KeyNotFoundException(WorkNotFoundMessage);
        using var conn = db.OpenScoped(workNode);
        return LoadSingleWork(conn, null, workId) ?? throw new KeyNotFoundException(WorkNotFoundMessage);
    }

    public (AudioAttachmentRecord Attachment, ScriptParser.ParsedScript Script) ReadScriptAttachment(
        string attachmentId
    )
    {
        var location = ResolveAttachmentFile(attachmentId);
        if (!File.Exists(location.Attachment.FilePath))
            throw new KeyNotFoundException("Script file is missing on disk.");
        var parsed = ScriptParser.ParseFile(location.Attachment.FilePath);
        return (location.Attachment, parsed);
    }

    public TrackMediaLocation ResolveTrackMedia(string trackId)
    {
        using var conn = db.OpenScoped(worksNode);
        using var cmd = Cmd(
            conn,
            null,
            "SELECT id, work_id, format, file_path FROM tracks WHERE account = $acct AND id = $tid",
            ("$tid", trackId)
        );
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            throw new KeyNotFoundException("Audio track not found.");

        var workId = reader.GetString(reader.GetOrdinal(WorkIdCol));
        var format = reader.GetString(reader.GetOrdinal("format"));
        var path = reader.GetString(reader.GetOrdinal("file_path"));
        if (!worksNode.Child(workId).Allows(AccessMode.Read))
            throw new KeyNotFoundException("Audio track not found.");
        return new TrackMediaLocation(trackId, workId, format, path);
    }

    public CoverMediaLocation ResolveWorkCover(string workId)
    {
        var workNode = worksNode.Child(workId);
        if (!workNode.Allows(AccessMode.Read))
            throw new KeyNotFoundException("Cover image not found.");
        using var conn = db.OpenScoped(workNode);
        using var cmd = Cmd(
            conn,
            null,
            "SELECT cover_path FROM works WHERE account = $acct AND id = $work",
            (WorkKey, workId)
        );
        var coverPath = cmd.ExecuteScalar() as string;
        if (string.IsNullOrWhiteSpace(coverPath))
            throw new KeyNotFoundException("Cover image not found.");
        return new CoverMediaLocation(workId, coverPath);
    }

    public AttachmentMediaLocation ResolveAttachmentFile(string attachmentId)
    {
        using var conn = db.OpenScoped(worksNode);
        using var cmd = Cmd(
            conn,
            null,
            """
            SELECT id, work_id, kind, title, format, track_id, size_bytes, file_path
            FROM attachments
            WHERE account = $acct AND id = $aid
            """,
            ("$aid", attachmentId)
        );
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            throw new KeyNotFoundException("Audio attachment not found.");

        var attachment = ReadAttachmentRow(reader);
        if (!worksNode.Child(attachment.WorkId).Allows(AccessMode.Read))
            throw new KeyNotFoundException("Audio attachment not found.");
        return new AttachmentMediaLocation(attachment);
    }

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string queryText, int limit)
    {
        if (string.IsNullOrWhiteSpace(queryText) || limit <= 0)
            return [];
        var needle = queryText.Trim();
        var matches = FetchReadableWorks().Where(w => WorkMatchesQuery(w, needle)).Take(limit);
        var results = new List<PluginSearchHit>();
        foreach (var work in matches)
        {
            var meta = new List<string>();
            if (!string.IsNullOrWhiteSpace(work.ReleaseCode))
                meta.Add(work.ReleaseCode);
            if (!string.IsNullOrWhiteSpace(work.Circle))
                meta.Add(work.Circle);
            meta.Add(work.Category);

            results.Add(
                new PluginSearchHit("Audio", work.Title, ResourceUriForWork(work.Id), string.Join(" · ", meta))
            );
        }
        return results;
    }

    internal static IReadOnlyList<AudioTrackRecord> PreferredTracks(AudioWorkRecord work)
    {
        var matching = work
            .Tracks.Where(t => string.Equals(t.VariantKey, work.PreferredVariant, StringComparison.Ordinal))
            .ToArray();
        return matching.Length > 0 ? matching : work.Tracks;
    }

    private HashSet<string>? ResolvePlaylistTracks(string? playlistId)
    {
        if (string.IsNullOrWhiteSpace(playlistId))
            return null;
        var playlist = FetchPlaylists()
            .FirstOrDefault(p => string.Equals(p.Id, playlistId.Trim(), StringComparison.Ordinal));
        return playlist is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : playlist.TrackIds.ToHashSet(StringComparer.Ordinal);
    }

    private static bool MatchesAudioFilter(
        AudioWorkRecord work,
        string scope,
        string? category,
        string? circle,
        string? voiceActor,
        string? tag,
        string? originId,
        string? gameId,
        HashSet<string>? playlistTrackIds,
        string? needle
    ) =>
        MatchesScope(work, scope)
        && (category is null || string.Equals(work.Category, category, StringComparison.OrdinalIgnoreCase))
        && (circle is null || string.Equals(work.Circle, circle, StringComparison.OrdinalIgnoreCase))
        && (
            voiceActor is null
            || work.VoiceActors.Any(v => string.Equals(v, voiceActor, StringComparison.OrdinalIgnoreCase))
        )
        && (tag is null || work.Tags.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)))
        && (
            originId is null
            || (work.Observations ?? []).Any(o => string.Equals(o.ConnectionId, originId, StringComparison.Ordinal))
        )
        && (gameId is null || string.Equals(work.GameId, gameId, StringComparison.Ordinal))
        && (playlistTrackIds is null || work.Tracks.Any(t => playlistTrackIds.Contains(t.Id)))
        && (needle is null || WorkMatchesQuery(work, needle));

    private static bool MatchesScope(AudioWorkRecord work, string scope) =>
        scope switch
        {
            "continue" => IsInContinueListening(work),
            "local" => work.HasLocal,
            "online" => work.HasOnline,
            "needs-match" => work.NeedsMatch,
            "favorites" => work.Favorite,
            _ => true,
        };

    private static IOrderedEnumerable<AudioWorkRecord> SortWorks(IEnumerable<AudioWorkRecord> seq, string sort) =>
        sort switch
        {
            "played" => seq.OrderByDescending(w => w.Progress?.LastPlayedAt ?? DateTimeOffset.MinValue)
                .ThenByDescending(w => w.CreatedAt),
            TitleCol => seq.OrderBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
            "rating" => seq.OrderByDescending(w => w.Rating)
                .ThenByDescending(w => w.Favorite)
                .ThenBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
            "duration" => seq.OrderByDescending(w => PreferredTracks(w).Sum(t => t.DurationMs))
                .ThenBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
            _ => seq.OrderByDescending(w => w.CreatedAt).ThenBy(w => w.Title, StringComparer.OrdinalIgnoreCase),
        };

    private static bool IsInContinueListening(AudioWorkRecord work) =>
        work.Progress is { Completed: false, PositionMs: > 0 };

    private static bool WorkMatchesQuery(AudioWorkRecord work, string needle) =>
        work.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.AltTitle.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.Category.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.ReleaseCode.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.Circle.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.Composer.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.GameTitle.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.Notes.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || work.VoiceActors.Any(v => v.Contains(needle, StringComparison.OrdinalIgnoreCase))
        || work.Tags.Any(t => t.Contains(needle, StringComparison.OrdinalIgnoreCase))
        || work.Tracks.Any(t => t.Title.Contains(needle, StringComparison.OrdinalIgnoreCase));

    private AudioWorkRecord[] FetchReadableWorks()
    {
        using var conn = db.OpenScoped(worksNode);
        var readableIds = worksNode.ReadableChildrenJson();
        var excludedIds = worksNode.ExcludedChildrenJson();
        var shells = new List<WorkShell>();
        using (
            var cmd = Cmd(
                conn,
                null,
                """
                SELECT id, category, title, alt_title, release_code, circle, composer,
                       voice_actors, release_date, tags, game_id, game_title,
                       favorite, rating, preferred_variant, notes, cover_path, created_at
                FROM works
                WHERE account = $acct
                  AND ($ids IS NULL OR id IN (SELECT value FROM json_each($ids)))
                  AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
                """,
                ("$ids", readableIds),
                ("$excluded", excludedIds)
            )
        )
        {
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                shells.Add(ReadWorkShell(reader));
        }

        if (shells.Count == 0)
            return [];

        var obsByWork = FetchObservations(conn, null);
        var tracksByWork = FetchTracksGrouped(conn, null);
        var attachByWork = FetchAttachmentsGrouped(conn, null);
        var sourcesByWork = FetchSourcesGrouped(conn, null);
        var overridesByWork = FetchOverrides(conn, null);
        var progressByWork = FetchProgressMap(conn, null);

        return shells
            .Select(shell =>
                AssembleWork(
                    shell,
                    progressByWork.GetValueOrDefault(shell.Id),
                    tracksByWork.GetValueOrDefault(shell.Id) ?? [],
                    attachByWork.GetValueOrDefault(shell.Id) ?? [],
                    sourcesByWork.GetValueOrDefault(shell.Id) ?? [],
                    obsByWork.GetValueOrDefault(shell.Id) ?? [],
                    overridesByWork.GetValueOrDefault(shell.Id)
                )
            )
            .ToArray();
    }

    private AudioWorkRecord? LoadSingleWork(SqliteConnection conn, SqliteTransaction? tx, string workId)
    {
        WorkShell? shell = null;
        using (
            var cmd = Cmd(
                conn,
                tx,
                """
                SELECT id, category, title, alt_title, release_code, circle, composer,
                       voice_actors, release_date, tags, game_id, game_title,
                       favorite, rating, preferred_variant, notes, cover_path, created_at
                FROM works
                WHERE account = $acct AND id = $work
                """,
                (WorkKey, workId)
            )
        )
        {
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
                shell = ReadWorkShell(reader);
        }

        if (shell is null)
            return null;

        var tracks = FetchTracksForWork(conn, tx, workId);
        var attachments = FetchAttachmentsForWork(conn, tx, workId);
        var sources = FetchSourcesForWork(conn, tx, workId);
        var obs = FetchObservations(conn, tx, workId).GetValueOrDefault(workId) ?? [];
        var overrides = FetchOverrides(conn, tx, workId).GetValueOrDefault(workId);
        var progress = FetchProgressForWork(conn, tx, workId);
        return AssembleWork(shell, progress, tracks, attachments, sources, obs, overrides);
    }

    private static AudioWorkRecord AssembleWork(
        WorkShell shell,
        AudioProgressRecord? progress,
        List<AudioTrackRecord> tracks,
        List<AudioAttachmentRecord> attachments,
        List<AudioCatalogMetadata> sources,
        List<AudioWorkObservationRecord> observations,
        Dictionary<string, string>? overrides
    )
    {
        var variants = tracks
            .GroupBy(t => t.VariantKey, StringComparer.Ordinal)
            .Select(group => new AudioVariantInfo(
                Key: group.Key,
                Label: AudioWorkScanner.VariantLabel(group.Key),
                TrackCount: group.Count(),
                TotalDurationMs: group.Sum(t => t.DurationMs),
                Lossless: group.Any(t => t.Lossless)
            ))
            .OrderByDescending(v => string.Equals(v.Key, shell.PreferredVariant, StringComparison.Ordinal))
            .ThenByDescending(v => v.Lossless)
            .ThenBy(v => v.Key, StringComparer.Ordinal)
            .ToArray();

        var primaryLocal = observations.FirstOrDefault(o => o.Local && o.Present)
            ?? observations.FirstOrDefault(o => o.Local);
        var hasLocal = observations.Any(o => o.Local && o.Present);
        var hasOnline = observations.Any(o => !o.Local && o.Present);

        string Resolve(string key, Func<AudioCatalogMetadata, string?> fromCatalog, string fallback) =>
            PickOverride(overrides, key, PickFirst(sources.Select(fromCatalog)), fallback);

        var title = Resolve(TitleCol, static s => s.Title, shell.Title);
        var altTitle = Resolve("alt_title", static s => s.AltTitle, shell.AltTitle);
        var category = Resolve("category", static s => s.Category, shell.Category);
        var releaseCode = Resolve("release_code", static s => s.ReleaseCode, shell.ReleaseCode);
        var circle = Resolve("circle", static s => s.Circle, shell.Circle);
        var composer = Resolve("composer", static s => s.Composer, shell.Composer);
        var releaseDate = Resolve("release_date", static s => s.ReleaseDate, shell.ReleaseDate);
        var notes = PickOverride(
            overrides,
            "notes",
            string.IsNullOrWhiteSpace(shell.Notes) ? PickFirst(sources.Select(static s => s.Summary)) : shell.Notes,
            shell.Notes
        );
        var voiceActors = PickListOverride(
            overrides,
            "voice_actors",
            shell.VoiceActors,
            sources.SelectMany(static s => s.VoiceActors ?? [])
        );
        var tags = PickListOverride(overrides, "tags", shell.Tags, sources.SelectMany(static s => s.Tags ?? []));
        var (gameId, gameTitle) = PickGameLink(overrides, shell.GameId, shell.GameTitle);
        var overriddenKeys = overrides is { Count: > 0 } ? overrides.Keys.Order(StringComparer.Ordinal).ToArray() : [];

        return new AudioWorkRecord(
            Id: shell.Id,
            OriginId: primaryLocal?.ConnectionId ?? string.Empty,
            RootPath: primaryLocal?.RootPath ?? string.Empty,
            Category: string.IsNullOrWhiteSpace(category) ? AudioWorkScanner.DefaultCategory : category,
            Title: string.IsNullOrWhiteSpace(title) ? shell.Title : title,
            AltTitle: altTitle,
            ReleaseCode: releaseCode,
            Circle: circle,
            Composer: composer,
            VoiceActors: voiceActors,
            ReleaseDate: releaseDate,
            Tags: tags,
            Favorite: shell.Favorite,
            Rating: shell.Rating,
            PreferredVariant: shell.PreferredVariant,
            Notes: notes,
            CoverPath: shell.CoverPath,
            Present: hasLocal || hasOnline,
            CreatedAt: shell.CreatedAt,
            Progress: progress,
            Variants: variants,
            Tracks: tracks,
            Attachments: attachments,
            CatalogLinks: sources,
            GameId: gameId,
            GameTitle: gameTitle,
            HasLocal: hasLocal,
            HasOnline: hasOnline,
            NeedsMatch: sources.Count == 0,
            Observations: observations,
            OverriddenFields: overriddenKeys
        );
    }

    private static string PickOverride(
        Dictionary<string, string>? overrides,
        string key,
        string catalogValue,
        string baseValue
    )
    {
        if (overrides is not null && overrides.TryGetValue(key, out var json))
            return JsonSerializer.Deserialize<string>(json) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(catalogValue) ? catalogValue : baseValue;
    }

    private static string[] PickListOverride(
        Dictionary<string, string>? overrides,
        string key,
        string[] baseValues,
        IEnumerable<string> catalogValues
    )
    {
        if (overrides is not null && overrides.TryGetValue(key, out var json))
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        return baseValues
            .Concat(catalogValues)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static (string GameId, string GameTitle) PickGameLink(
        Dictionary<string, string>? overrides,
        string baseId,
        string baseTitle
    )
    {
        if (overrides is not null && overrides.TryGetValue("game", out var json))
        {
            var pair = JsonSerializer.Deserialize<AudioGameLinkOverride>(json);
            return (pair?.GameId ?? string.Empty, pair?.GameTitle ?? string.Empty);
        }
        return (baseId, baseTitle);
    }

    private static string PickFirst(IEnumerable<string?> values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? string.Empty;

    private Dictionary<string, List<AudioWorkObservationRecord>> FetchObservations(
        SqliteConnection conn,
        SqliteTransaction? tx,
        string? workId = null
    )
    {
        var map = new Dictionary<string, List<AudioWorkObservationRecord>>(StringComparer.Ordinal);
        using var cmd = workId is null
            ? Cmd(
                conn,
                tx,
                """
                SELECT o.connection_id, o.work_id, o.local, o.provider, o.external_id,
                       o.root_path, o.status, o.present, COALESCE(c.label, o.provider) AS conn_label
                FROM observations o
                LEFT JOIN connections c ON c.account = o.account AND c.id = o.connection_id
                WHERE o.account = $acct
                ORDER BY o.present DESC, o.local DESC, o.root_path, o.external_id
                """
            )
            : Cmd(
                conn,
                tx,
                """
                SELECT o.connection_id, o.work_id, o.local, o.provider, o.external_id,
                       o.root_path, o.status, o.present, COALESCE(c.label, o.provider) AS conn_label
                FROM observations o
                LEFT JOIN connections c ON c.account = o.account AND c.id = o.connection_id
                WHERE o.account = $acct AND o.work_id = $work
                ORDER BY o.present DESC, o.local DESC, o.root_path, o.external_id
                """,
                (WorkKey, workId)
            );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var wid = reader.GetString(reader.GetOrdinal(WorkIdCol));
            if (!map.TryGetValue(wid, out var list))
            {
                list = [];
                map[wid] = list;
            }
            list.Add(
                new AudioWorkObservationRecord(
                    ConnectionId: reader.GetString(reader.GetOrdinal("connection_id")),
                    Local: reader.GetInt64(reader.GetOrdinal("local")) != 0,
                    Provider: reader.GetString(reader.GetOrdinal("provider")),
                    ExternalId: reader.GetString(reader.GetOrdinal("external_id")),
                    RootPath: reader.GetString(reader.GetOrdinal("root_path")),
                    Status: reader.GetString(reader.GetOrdinal("status")),
                    Label: reader.GetString(reader.GetOrdinal("conn_label")),
                    Present: reader.GetInt64(reader.GetOrdinal("present")) != 0
                )
            );
        }
        return map;
    }

    private Dictionary<string, Dictionary<string, string>> FetchOverrides(
        SqliteConnection conn,
        SqliteTransaction? tx,
        string? workId = null
    )
    {
        var sql = workId is null
            ? "SELECT work_id, field, value_json FROM overrides WHERE account = $acct"
            : "SELECT work_id, field, value_json FROM overrides WHERE account = $acct AND work_id = $work";
        using var cmd = workId is null ? Cmd(conn, tx, sql) : Cmd(conn, tx, sql, (WorkKey, workId));
        using var reader = cmd.ExecuteReader();
        var workOrd = reader.GetOrdinal(WorkIdCol);
        var fieldOrd = reader.GetOrdinal("field");
        var valueOrd = reader.GetOrdinal("value_json");
        var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        while (reader.Read())
        {
            var wid = reader.GetString(workOrd);
            if (!map.TryGetValue(wid, out var dict))
                map[wid] = dict = new(StringComparer.Ordinal);
            dict[reader.GetString(fieldOrd)] = reader.GetString(valueOrd);
        }
        return map;
    }

    private List<AudioTrackRecord> FetchTracksForWork(SqliteConnection conn, SqliteTransaction? tx, string workId)
    {
        var list = new List<AudioTrackRecord>();
        using var cmd = Cmd(
            conn,
            tx,
            """
            SELECT id, work_id, variant_key, disc_number, track_number, title, artist, format,
                   bitrate_kbps, sample_rate_hz, lossless, duration_ms, is_cue_virtual,
                   start_offset_ms, end_offset_ms, file_path, script_attachment_id
            FROM tracks
            WHERE account = $acct AND work_id = $work
            ORDER BY variant_key, disc_number, track_number, start_offset_ms
            """,
            (WorkKey, workId)
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add(ReadTrackRow(reader));
        return list;
    }

    private Dictionary<string, List<AudioTrackRecord>> FetchTracksGrouped(SqliteConnection conn, SqliteTransaction? tx)
    {
        var map = new Dictionary<string, List<AudioTrackRecord>>(StringComparer.Ordinal);
        using var cmd = Cmd(
            conn,
            tx,
            """
            SELECT id, work_id, variant_key, disc_number, track_number, title, artist, format,
                   bitrate_kbps, sample_rate_hz, lossless, duration_ms, is_cue_virtual,
                   start_offset_ms, end_offset_ms, file_path, script_attachment_id
            FROM tracks
            WHERE account = $acct
            ORDER BY work_id, variant_key, disc_number, track_number, start_offset_ms
            """
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var row = ReadTrackRow(reader);
            if (!map.TryGetValue(row.WorkId, out var list))
            {
                list = [];
                map[row.WorkId] = list;
            }
            list.Add(row);
        }
        return map;
    }

    private List<AudioAttachmentRecord> FetchAttachmentsForWork(
        SqliteConnection conn,
        SqliteTransaction? tx,
        string workId
    )
    {
        var list = new List<AudioAttachmentRecord>();
        using var cmd = Cmd(
            conn,
            tx,
            """
            SELECT id, work_id, kind, title, format, track_id, size_bytes, file_path
            FROM attachments
            WHERE account = $acct AND work_id = $work
            ORDER BY kind, title
            """,
            (WorkKey, workId)
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add(ReadAttachmentRow(reader));
        return list;
    }

    private Dictionary<string, List<AudioAttachmentRecord>> FetchAttachmentsGrouped(
        SqliteConnection conn,
        SqliteTransaction? tx
    )
    {
        var map = new Dictionary<string, List<AudioAttachmentRecord>>(StringComparer.Ordinal);
        using var cmd = Cmd(
            conn,
            tx,
            """
            SELECT id, work_id, kind, title, format, track_id, size_bytes, file_path
            FROM attachments
            WHERE account = $acct
            ORDER BY work_id, kind, title
            """
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var row = ReadAttachmentRow(reader);
            if (!map.TryGetValue(row.WorkId, out var list))
            {
                list = [];
                map[row.WorkId] = list;
            }
            list.Add(row);
        }
        return map;
    }

    private List<AudioCatalogMetadata> FetchSourcesForWork(SqliteConnection conn, SqliteTransaction? tx, string workId)
    {
        var list = new List<AudioCatalogMetadata>();
        using var cmd = Cmd(
            conn,
            tx,
            "SELECT metadata FROM sources WHERE account = $acct AND work_id = $work ORDER BY imported_at, provider_id",
            (WorkKey, workId)
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add(
                JsonSerializer.Deserialize<AudioCatalogMetadata>(reader.GetString(reader.GetOrdinal("metadata")))!
            );
        return list;
    }

    private Dictionary<string, List<AudioCatalogMetadata>> FetchSourcesGrouped(
        SqliteConnection conn,
        SqliteTransaction? tx
    )
    {
        var map = new Dictionary<string, List<AudioCatalogMetadata>>(StringComparer.Ordinal);
        using var cmd = Cmd(
            conn,
            tx,
            "SELECT work_id, metadata FROM sources WHERE account = $acct ORDER BY work_id, imported_at, provider_id"
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var workId = reader.GetString(reader.GetOrdinal(WorkIdCol));
            if (!map.TryGetValue(workId, out var list))
            {
                list = [];
                map[workId] = list;
            }
            list.Add(
                JsonSerializer.Deserialize<AudioCatalogMetadata>(reader.GetString(reader.GetOrdinal("metadata")))!
            );
        }
        return map;
    }

    private AudioProgressRecord? FetchProgressForWork(SqliteConnection conn, SqliteTransaction? tx, string workId)
    {
        using var cmd = Cmd(
            conn,
            tx,
            """
            SELECT work_id, track_id, variant_key, position_ms, completed, last_played_at
            FROM progress
            WHERE account = $acct AND work_id = $work
            """,
            (WorkKey, workId)
        );
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadProgressRow(reader) : null;
    }

    private Dictionary<string, AudioProgressRecord> FetchProgressMap(SqliteConnection conn, SqliteTransaction? tx)
    {
        var map = new Dictionary<string, AudioProgressRecord>(StringComparer.Ordinal);
        using var cmd = Cmd(
            conn,
            tx,
            "SELECT work_id, track_id, variant_key, position_ms, completed, last_played_at FROM progress WHERE account = $acct"
        );
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var row = ReadProgressRow(reader);
            map[row.WorkId] = row;
        }
        return map;
    }

    private List<AudioOriginRecord> FetchConnections()
    {
        var activeProviders = accountProviderList.ToDictionary(p => p.Id, StringComparer.Ordinal);
        return ReadRows(
            originsNode,
            """
            SELECT c.id, c.provider, c.external_id, c.local, c.root_path, c.label, c.credential, c.last_synced,
                   (SELECT COUNT(*) FROM observations o WHERE o.account = c.account AND o.connection_id = c.id AND o.present = 1) AS work_count
            FROM connections c
            WHERE c.account = $acct
            ORDER BY c.local DESC, c.label, c.root_path
            """,
            reader =>
            {
                var provider = reader.GetString(reader.GetOrdinal("provider"));
                var isLocal = reader.GetInt64(reader.GetOrdinal("local")) != 0;
                var credential = reader.GetString(reader.GetOrdinal("credential"));
                var syncedIdx = reader.GetOrdinal("last_synced");
                var connected =
                    isLocal
                    || (
                        activeProviders.TryGetValue(provider, out var accountProvider)
                        && (!accountProvider.UsesToken || !string.IsNullOrEmpty(credential))
                    );
                return new AudioOriginRecord(
                    Id: reader.GetString(reader.GetOrdinal("id")),
                    Scanner: provider,
                    RootPath: reader.GetString(reader.GetOrdinal("root_path")),
                    Label: reader.GetString(reader.GetOrdinal("label")),
                    LastSyncedAt: reader.IsDBNull(syncedIdx) ? null : ParseIso(reader.GetString(syncedIdx)),
                    WorkCount: reader.GetInt32(reader.GetOrdinal("work_count")),
                    Local: isLocal,
                    Connected: connected,
                    ExternalId: reader.GetString(reader.GetOrdinal("external_id"))
                );
            }
        );
    }

    private List<AudioPlaylistRecord> FetchPlaylists() =>
        ReadRows(
            worksNode,
            "SELECT id, name, description, track_ids, updated_at FROM playlists WHERE account = $acct ORDER BY name",
            reader => new AudioPlaylistRecord(
                Id: reader.GetString(reader.GetOrdinal("id")),
                Name: reader.GetString(reader.GetOrdinal("name")),
                Description: reader.GetString(reader.GetOrdinal("description")),
                TrackIds: JsonSerializer.Deserialize<string[]>(reader.GetString(reader.GetOrdinal("track_ids"))) ?? [],
                UpdatedAt: ParseIso(reader.GetString(reader.GetOrdinal("updated_at")))
            )
        );

    private List<T> ReadRows<T>(ResourceNode scopeNode, string sql, Func<DbDataReader, T> map)
    {
        using var conn = db.OpenScoped(scopeNode);
        using var cmd = Cmd(conn, null, sql);
        using var reader = cmd.ExecuteReader();
        var items = new List<T>();
        while (reader.Read())
            items.Add(map(reader));
        return items;
    }

    private void PublishAudioChanged(string reason) =>
        broadcaster?.Publish(PluginProject.Id, "audio.changed", new { reason });

    private void TrySyncCalendarCompletion(AudioWorkRecord work, DateTimeOffset finishedAt)
    {
        if (availability is null || !availability.IsActive(AudioCalendarSync.CalendarPluginId))
            return;
        try
        {
            AudioCalendarSync.RecordCompletedWork(services, worksNode, work, finishedAt);
        }
        catch (Exception error) when (error is KeyNotFoundException or AccessDeniedException or AccessRequiredException)
        {
            // Calendar milestone logging is optional.
        }
    }

    private static WorkShell ReadWorkShell(DbDataReader reader) =>
        new(
            Id: reader.GetString(reader.GetOrdinal("id")),
            Category: reader.GetString(reader.GetOrdinal("category")),
            Title: reader.GetString(reader.GetOrdinal(TitleCol)),
            AltTitle: reader.GetString(reader.GetOrdinal("alt_title")),
            ReleaseCode: reader.GetString(reader.GetOrdinal("release_code")),
            Circle: reader.GetString(reader.GetOrdinal("circle")),
            Composer: reader.GetString(reader.GetOrdinal("composer")),
            VoiceActors: JsonSerializer.Deserialize<string[]>(reader.GetString(reader.GetOrdinal("voice_actors")))
                ?? [],
            ReleaseDate: reader.GetString(reader.GetOrdinal("release_date")),
            Tags: JsonSerializer.Deserialize<string[]>(reader.GetString(reader.GetOrdinal("tags"))) ?? [],
            GameId: reader.GetString(reader.GetOrdinal("game_id")),
            GameTitle: reader.GetString(reader.GetOrdinal("game_title")),
            Favorite: reader.GetInt64(reader.GetOrdinal("favorite")) != 0,
            Rating: reader.GetInt32(reader.GetOrdinal("rating")),
            PreferredVariant: reader.GetString(reader.GetOrdinal("preferred_variant")),
            Notes: reader.GetString(reader.GetOrdinal("notes")),
            CoverPath: reader.GetString(reader.GetOrdinal("cover_path")),
            CreatedAt: ParseIso(reader.GetString(reader.GetOrdinal("created_at")))
        );

    private static AudioTrackRecord ReadTrackRow(DbDataReader reader) =>
        new(
            Id: reader.GetString(reader.GetOrdinal("id")),
            WorkId: reader.GetString(reader.GetOrdinal(WorkIdCol)),
            VariantKey: reader.GetString(reader.GetOrdinal("variant_key")),
            DiscNumber: reader.GetInt32(reader.GetOrdinal("disc_number")),
            TrackNumber: reader.GetInt32(reader.GetOrdinal("track_number")),
            Title: reader.GetString(reader.GetOrdinal(TitleCol)),
            Artist: reader.GetString(reader.GetOrdinal("artist")),
            Format: reader.GetString(reader.GetOrdinal("format")),
            BitrateKbps: reader.GetInt32(reader.GetOrdinal("bitrate_kbps")),
            SampleRateHz: reader.GetInt32(reader.GetOrdinal("sample_rate_hz")),
            Lossless: reader.GetInt64(reader.GetOrdinal("lossless")) != 0,
            DurationMs: reader.GetInt64(reader.GetOrdinal("duration_ms")),
            IsCueVirtual: reader.GetInt64(reader.GetOrdinal("is_cue_virtual")) != 0,
            StartOffsetMs: reader.GetInt64(reader.GetOrdinal("start_offset_ms")),
            EndOffsetMs: reader.GetInt64(reader.GetOrdinal("end_offset_ms")),
            FilePath: reader.GetString(reader.GetOrdinal("file_path")),
            ScriptAttachmentId: reader.GetString(reader.GetOrdinal("script_attachment_id"))
        );

    private static AudioAttachmentRecord ReadAttachmentRow(DbDataReader reader) =>
        new(
            Id: reader.GetString(reader.GetOrdinal("id")),
            WorkId: reader.GetString(reader.GetOrdinal(WorkIdCol)),
            Kind: reader.GetString(reader.GetOrdinal("kind")),
            Title: reader.GetString(reader.GetOrdinal(TitleCol)),
            Format: reader.GetString(reader.GetOrdinal("format")),
            TrackId: reader.GetString(reader.GetOrdinal("track_id")),
            SizeBytes: reader.GetInt64(reader.GetOrdinal("size_bytes")),
            FilePath: reader.GetString(reader.GetOrdinal("file_path"))
        );

    private static AudioProgressRecord ReadProgressRow(DbDataReader reader) =>
        new(
            WorkId: reader.GetString(reader.GetOrdinal(WorkIdCol)),
            TrackId: reader.GetString(reader.GetOrdinal("track_id")),
            VariantKey: reader.GetString(reader.GetOrdinal("variant_key")),
            PositionMs: reader.GetInt64(reader.GetOrdinal("position_ms")),
            Completed: reader.GetInt64(reader.GetOrdinal("completed")) != 0,
            LastPlayedAt: ParseIso(reader.GetString(reader.GetOrdinal("last_played_at")))
        );

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTimeOffset ParseIso(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private IDataProtector Protector(string provider, string externalId) =>
        protection.CreateProtector("LazyTuiHub.Audio.Bindings", originsNode.CurrentSpace, provider, externalId);

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Callers pass static SQL literals and bind all runtime values as parameters."
    )]
    private SqliteCommand Cmd(
        SqliteConnection conn,
        SqliteTransaction? tx,
        string sql,
        params (string Name, object? Value)[] values
    )
    {
        var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.AddValue(AccountKey, worksNode.CurrentSpace);
        cmd.AddValues(values);
        return cmd;
    }

    internal sealed record TrackMediaLocation(string TrackId, string WorkId, string Format, string FilePath);

    internal sealed record CoverMediaLocation(string WorkId, string CoverPath);

    internal sealed record AttachmentMediaLocation(AudioAttachmentRecord Attachment);

    private sealed record AudioGameLinkOverride(string GameId, string GameTitle);

    private sealed record WorkShell(
        string Id,
        string Category,
        string Title,
        string AltTitle,
        string ReleaseCode,
        string Circle,
        string Composer,
        string[] VoiceActors,
        string ReleaseDate,
        string[] Tags,
        string GameId,
        string GameTitle,
        bool Favorite,
        int Rating,
        string PreferredVariant,
        string Notes,
        string CoverPath,
        DateTimeOffset CreatedAt
    );
}
