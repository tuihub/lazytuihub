using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Audio.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed class AudioServiceEndpoint(
    AudioStore store,
    ILogger<AudioServiceEndpoint> logger,
    IMediaTicketService? tickets = null
) : AudioService.AudioServiceBase
{
    private const string WorksCollection = "works";
    private const string InvalidWorkReason = "INVALID_WORK_NAME";
    private const string ConnectionsCollection = "connections";
    private const string InvalidConnectionReason = "INVALID_CONNECTION_NAME";

    public override Task<SearchAudioCatalogResponse> SearchAudioCatalog(
        SearchAudioCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                if (request.PageSize < 0)
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_PAGE_SIZE",
                        "Page size cannot be negative."
                    );
                var offset = ParsePageOffset(request.PageToken);
                var candidates = await store.SearchCatalogAsync(
                    request.ProviderId,
                    request.Query,
                    context.CancellationToken
                );
                var size = request.PageSize > 0 ? request.PageSize : candidates.Length;
                var page = candidates.Skip(offset).Take(size).ToArray();
                var response = new SearchAudioCatalogResponse();
                response.Candidates.AddRange(page.Select(AudioProtoMapper.ToCandidate));
                if (size > 0 && offset + size < candidates.Length)
                    response.NextPageToken = (offset + size).ToString(CultureInfo.InvariantCulture);
                return response;
            },
            logger,
            TranslateAudioErrors
        );

    public override Task<LinkAudioCatalogResponse> LinkAudioCatalog(
        LinkAudioCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var updated = await store.LinkCatalogAsync(
                    ParseWorkId(request.Work),
                    request.ProviderId,
                    request.ExternalId,
                    context.CancellationToken
                );
                return new LinkAudioCatalogResponse { Detail = AudioProtoMapper.ToWorkDetail(updated, store, tickets) };
            },
            logger,
            TranslateAudioErrors
        );

    public override Task<UnlinkAudioCatalogResponse> UnlinkAudioCatalog(
        UnlinkAudioCatalogRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var updated = store.UnlinkCatalog(
                ParseWorkId(request.Work),
                request.ProviderId,
                EmptyToNull(request.ExternalId)
            );
            return new UnlinkAudioCatalogResponse { Detail = AudioProtoMapper.ToWorkDetail(updated, store, tickets) };
        });

    public override Task<FillAudioWorkResponse> FillAudioWork(
        FillAudioWorkRequest request,
        ServerCallContext context
    ) =>
        RunAsync(async () =>
        {
            var (updated, linked) = await store.FillWorkAsync(ParseWorkId(request.Work), context.CancellationToken);
            return new FillAudioWorkResponse
            {
                Detail = AudioProtoMapper.ToWorkDetail(updated, store, tickets),
                LinkedCount = linked,
            };
        });

    public override Task<ConnectAudioAccountResponse> ConnectAudioAccount(
        ConnectAudioAccountRequest request,
        ServerCallContext context
    ) =>
        RunAsync(async () =>
        {
            var (conn, synced) = await store.ConnectAccountAsync(
                request.ProviderId,
                request.Secret,
                context.CancellationToken
            );
            return new ConnectAudioAccountResponse
            {
                Connection = AudioProtoMapper.ToOriginInfo(conn),
                SyncedCount = synced,
            };
        });

    public override Task<SyncAudioConnectionResponse> SyncAudioConnection(
        SyncAudioConnectionRequest request,
        ServerCallContext context
    ) =>
        RunAsync(async () =>
        {
            var (conn, synced) = await store.SyncConnectionAsync(
                ParseConnectionId(request.Connection),
                context.CancellationToken
            );
            return new SyncAudioConnectionResponse
            {
                Connection = AudioProtoMapper.ToOriginInfo(conn),
                SyncedCount = synced,
            };
        });

    public override Task<DisconnectAudioConnectionResponse> DisconnectAudioConnection(
        DisconnectAudioConnectionRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var connectionId = ParseConnectionId(request.Connection);
            var conn = store.DisconnectConnection(connectionId);
            return new DisconnectAudioConnectionResponse { Connection = AudioProtoMapper.ToOriginInfo(conn) };
        });

    public override Task<InspectAudioScriptResponse> InspectAudioScript(
        InspectAudioScriptRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var attachmentId = ApiErrors.ParseResourceId(request.Attachment, "attachments", "INVALID_ATTACHMENT_NAME");
            var (attachment, script) = store.ReadScriptAttachment(attachmentId);
            var response = new InspectAudioScriptResponse
            {
                AttachmentId = attachment.Id,
                Title = attachment.Title,
                Format = script.Format,
                Timed = script.Timed,
            };
            response.Cues.AddRange(
                script.Cues.Select(cue => new AudioScriptCueView
                {
                    CueStart = Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, cue.StartOffsetMs))),
                    CueEnd = cue.EndOffsetMs.HasValue
                        ? Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, cue.EndOffsetMs.Value)))
                        : null,
                    Text = cue.Text,
                })
            );
            return response;
        });

    public override Task<SaveAudioPlaylistResponse> SaveAudioPlaylist(
        SaveAudioPlaylistRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var saved = store.SavePlaylist(
                EmptyToNull(request.PlaylistId),
                request.DisplayName,
                request.Description,
                request.TrackIds
            );
            return new SaveAudioPlaylistResponse { Playlist = AudioProtoMapper.ToPlaylistInfo(saved) };
        });

    public override Task<RemoveAudioPlaylistResponse> RemoveAudioPlaylist(
        RemoveAudioPlaylistRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var playlistId = ApiErrors.ParseResourceId(request.Playlist, "playlists", "INVALID_PLAYLIST_NAME");
            store.RemovePlaylist(playlistId);
            return new RemoveAudioPlaylistResponse { PlaylistId = playlistId };
        });

    public override Task<RecordAudioProgressResponse> RecordAudioProgress(
        RecordAudioProgressRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var posMs = request.Position is not null
                ? Math.Max(0L, (long)Math.Round(request.Position.ToTimeSpan().TotalMilliseconds))
                : 0L;
            var progress = store.RecordProgress(
                ParseWorkId(request.Work),
                request.TrackId,
                EmptyToNull(request.VariantKey),
                posMs,
                request.Completed
            );
            return new RecordAudioProgressResponse { Progress = AudioProtoMapper.ToProgressView(progress) };
        });

    public override Task<InspectAudioWorkResponse> InspectAudioWork(
        InspectAudioWorkRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var work = store.InspectWork(ParseWorkId(request.Work));
            return new InspectAudioWorkResponse { Detail = AudioProtoMapper.ToWorkDetail(work, store, tickets) };
        });

    public override Task<EditAudioWorkResponse> EditAudioWork(
        EditAudioWorkRequest request,
        ServerCallContext context
    ) => RunSync(() => ApplyEditWork(request));

    public override Task<QueryAudioWorksResponse> QueryAudioWorks(
        QueryAudioWorksRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var filter = new AudioQueryFilter(
                Query: request.Query ?? string.Empty,
                Scope: string.IsNullOrWhiteSpace(request.Scope) ? "all" : request.Scope,
                Category: EmptyToNull(request.Category),
                Circle: EmptyToNull(request.Circle),
                VoiceActor: EmptyToNull(request.VoiceActor),
                Tag: EmptyToNull(request.Tag),
                OriginId: EmptyToNull(request.OriginId),
                PlaylistId: EmptyToNull(request.PlaylistId),
                GameId: EmptyToNull(request.GameId),
                Sort: string.IsNullOrWhiteSpace(request.Sort) ? "recent" : request.Sort
            );
            var response = new QueryAudioWorksResponse();
            foreach (var work in store.QueryWorks(filter))
                response.Works.Add(AudioProtoMapper.ToWorkSummary(work, store, tickets));
            return response;
        });

    public override Task<InspectAudioResponse> InspectAudio(InspectAudioRequest request, ServerCallContext context) =>
        RunSync(() => AudioProtoMapper.ToInspectResponse(store.InspectLibrary()));

    public override Task<ScanAudioOriginResponse> ScanAudioOrigin(
        ScanAudioOriginRequest request,
        ServerCallContext context
    ) =>
        RunAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(request.RootPath))
                throw RpcErrors.Create(
                    StatusCode.InvalidArgument,
                    "MISSING_ROOT_PATH",
                    "Provide a local audio directory path."
                );
            var summary = await store.ScanOriginAsync(
                request.Scanner,
                request.RootPath,
                EmptyToNull(request.Label),
                context.CancellationToken
            );
            var response = new ScanAudioOriginResponse
            {
                Origin = AudioProtoMapper.ToOriginInfo(summary.Origin),
                WorksAffected = summary.WorksAffected,
                TracksIndexed = summary.TracksIndexed,
            };
            response.UnreadablePaths.AddRange(summary.UnreadablePaths);
            return response;
        });

    public override Task<RemoveAudioOriginResponse> RemoveAudioOrigin(
        RemoveAudioOriginRequest request,
        ServerCallContext context
    ) =>
        RunSync(() =>
        {
            var id = ApiErrors.ParseResourceId(request.Origin, "origins", "INVALID_ORIGIN_NAME");
            store.RemoveOrigin(id);
            return new RemoveAudioOriginResponse { OriginId = id };
        });

    private Task<T> RunSync<T>(Func<T> work) => Task.FromResult(ApiErrors.Run(work, logger));

    private EditAudioWorkResponse ApplyEditWork(EditAudioWorkRequest request)
    {
        var updated = store.EditWork(
            ParseWorkId(request.Work),
            title: OptionalString(request.HasTitle, request.Title),
            altTitle: OptionalString(request.HasAltTitle, request.AltTitle),
            category: OptionalString(request.HasCategory, request.Category),
            releaseCode: OptionalString(request.HasReleaseCode, request.ReleaseCode),
            circle: OptionalString(request.HasCircle, request.Circle),
            composer: OptionalString(request.HasComposer, request.Composer),
            releaseDate: OptionalString(request.HasReleased, request.Released),
            updateVoiceActors: request.UpdateVoiceActors,
            voiceActors: request.VoiceActors,
            updateTags: request.UpdateTags,
            tags: request.Tags,
            favorite: request.HasFavorite ? request.Favorite : null,
            rating: request.HasRating ? request.Rating : null,
            preferredVariant: OptionalString(request.HasPreferredVariant, request.PreferredVariant),
            notes: OptionalString(request.HasNotes, request.Notes),
            updateGameLink: request.UpdateGameLink,
            gameId: request.GameId,
            gameTitle: request.GameTitle
        );
        return new EditAudioWorkResponse { Detail = AudioProtoMapper.ToWorkDetail(updated, store, tickets) };
    }

    private static RpcException? TranslateAudioErrors(Exception error) =>
        error switch
        {
            DirectoryNotFoundException => RpcErrors.Create(
                StatusCode.InvalidArgument,
                "DIRECTORY_NOT_FOUND",
                error.Message
            ),
            HttpRequestException => RpcErrors.Create(StatusCode.Unavailable, "UPSTREAM_UNAVAILABLE", error.Message),
            _ => null,
        };

    private Task<T> RunAsync<T>(Func<Task<T>> action) => ApiErrors.RunAsync(action, logger, TranslateAudioErrors);

    private static string ParseWorkId(string name) =>
        ApiErrors.ParseResourceId(name, WorksCollection, InvalidWorkReason);

    private static string ParseConnectionId(string name) =>
        ApiErrors.ParseResourceId(name, ConnectionsCollection, InvalidConnectionReason);

    private static string? OptionalString(bool present, string value) => present ? value : null;

    private static int ParsePageOffset(string? token)
    {
        if (string.IsNullOrEmpty(token))
            return 0;
        if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var offset))
            return offset;
        throw RpcErrors.Create(StatusCode.InvalidArgument, "INVALID_PAGE_TOKEN", "The page token is invalid.");
    }

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
