using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Audio.V1;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static class AudioProtoMapper
{
    private static readonly string MediaRoot = $"/api/plugins/{PluginProject.Id}/media";

    public static InspectAudioResponse ToInspectResponse(AudioInspection inspection)
    {
        var response = new InspectAudioResponse
        {
            Permissions = new AudioPermissions
            {
                CanEdit = inspection.CanEdit,
                CanManageOrigins = inspection.CanManageOrigins,
            },
            ScopeCounts = new AudioScopeCounts
            {
                All = inspection.AllCount,
                ContinueListening = inspection.ContinueListeningCount,
                Local = inspection.LocalCount,
                Online = inspection.OnlineCount,
                NeedsMatch = inspection.NeedsMatchCount,
                Favorites = inspection.FavoriteCount,
            },
        };
        response.Scanners.AddRange(
            inspection.Scanners.Select(static d => new AudioScannerInfo
            {
                Id = d.Id,
                DisplayName = d.DisplayName,
                Description = d.Description,
            })
        );
        response.Origins.AddRange(inspection.Origins.Select(ToOriginInfo));
        response.AccountProviders.AddRange(
            inspection.AccountProviders.Select(static p => new AudioAccountProviderInfo
            {
                Id = p.Id,
                DisplayName = p.DisplayName,
                LoginUri = p.SignInPage,
                UsesToken = p.UsesToken,
                CredentialLabel = p.CredentialLabel,
            })
        );
        response.Catalogs.AddRange(
            inspection.Catalogs.Select(static c => new AudioCatalogInfo
            {
                ProviderId = c.ProviderId,
                DisplayName = c.DisplayName,
                Available = c.Available,
                Detail = c.Detail,
                SupportsCodeLookup = c.SupportsCodeLookup,
            })
        );
        response.Playlists.AddRange(inspection.Playlists.Select(ToPlaylistInfo));
        response.Categories.AddRange(inspection.Categories);
        response.Circles.AddRange(inspection.Circles);
        response.VoiceActors.AddRange(inspection.VoiceActors);
        response.Tags.AddRange(inspection.Tags);
        return response;
    }

    public static AudioOriginInfo ToOriginInfo(AudioOriginRecord origin) =>
        new()
        {
            Id = origin.Id,
            Scanner = origin.Scanner,
            RootPath = origin.RootPath,
            Label = origin.Label,
            LastSyncTime = origin.LastSyncedAt.HasValue
                ? Timestamp.FromDateTimeOffset(origin.LastSyncedAt.Value)
                : null,
            WorkCount = origin.WorkCount,
            Local = origin.Local,
            Connected = origin.Connected,
            ExternalId = origin.ExternalId,
        };

    public static AudioPlaylistInfo ToPlaylistInfo(AudioPlaylistRecord playlist)
    {
        var info = new AudioPlaylistInfo
        {
            Id = playlist.Id,
            DisplayName = playlist.Name,
            Description = playlist.Description,
            UpdateTime = Timestamp.FromDateTimeOffset(playlist.UpdatedAt),
        };
        info.TrackIds.AddRange(playlist.TrackIds);
        return info;
    }

    public static AudioProgressView ToProgressView(AudioProgressRecord progress) =>
        new()
        {
            TrackId = progress.TrackId,
            VariantKey = progress.VariantKey,
            Position = Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, progress.PositionMs))),
            Completed = progress.Completed,
            LastPlayTime = Timestamp.FromDateTimeOffset(progress.LastPlayedAt),
        };

    public static AudioWorkSummary ToWorkSummary(AudioWorkRecord work, AudioStore store, IMediaTicketService? tickets)
    {
        var preferredTracks = AudioStore.PreferredTracks(work);
        var requiredUri = store.ResourceUriForWork(work.Id);
        var summary = new AudioWorkSummary
        {
            Id = work.Id,
            Category = work.Category,
            Title = work.Title,
            AltTitle = work.AltTitle,
            ReleaseCode = work.ReleaseCode,
            Circle = work.Circle,
            Composer = work.Composer,
            Released = work.ReleaseDate,
            Favorite = work.Favorite,
            Rating = work.Rating,
            PreferredVariant = work.PreferredVariant,
            TrackCount = preferredTracks.Count,
            TotalDuration = Duration.FromTimeSpan(
                TimeSpan.FromMilliseconds(Math.Max(0L, preferredTracks.Sum(t => t.DurationMs)))
            ),
            HasLossless = preferredTracks.Any(t => t.Lossless),
            HasScript = work.Attachments.Any(a => string.Equals(a.Kind, "script", StringComparison.Ordinal)),
            CoverUri = string.IsNullOrWhiteSpace(work.CoverPath)
                ? string.Empty
                : SignUri($"{MediaRoot}/covers/{Uri.EscapeDataString(work.Id)}", requiredUri, tickets),
            Progress = work.Progress is not null ? ToProgressView(work.Progress) : null,
            Present = work.Present,
            CreateTime = Timestamp.FromDateTimeOffset(work.CreatedAt),
            GameId = work.GameId,
            GameTitle = work.GameTitle,
            HasLocal = work.HasLocal,
            HasOnline = work.HasOnline,
            NeedsMatch = work.NeedsMatch,
        };
        summary.VoiceActors.AddRange(work.VoiceActors);
        summary.Tags.AddRange(work.Tags);
        summary.Variants.AddRange(work.Variants.Select(v => v.Key));
        return summary;
    }

    public static AudioWorkDetail ToWorkDetail(AudioWorkRecord work, AudioStore store, IMediaTicketService? tickets)
    {
        var requiredUri = store.ResourceUriForWork(work.Id);
        var detail = new AudioWorkDetail
        {
            Summary = ToWorkSummary(work, store, tickets),
            Notes = work.Notes,
            RootPath = work.RootPath,
            CanEdit = store.CanEditWork(work.Id),
        };
        detail.Variants.AddRange(
            work.Variants.Select(v => new AudioVariantView
            {
                Key = v.Key,
                Label = v.Label,
                TrackCount = v.TrackCount,
                TotalDuration = Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, v.TotalDurationMs))),
                Lossless = v.Lossless,
            })
        );
        detail.Tracks.AddRange(
            work.Tracks.Select(t => new AudioTrackView
            {
                Id = t.Id,
                VariantKey = t.VariantKey,
                DiscNumber = t.DiscNumber,
                TrackNumber = t.TrackNumber,
                Title = t.Title,
                Artist = t.Artist,
                Format = t.Format,
                BitrateKbps = t.BitrateKbps,
                SampleRateHz = t.SampleRateHz,
                Lossless = t.Lossless,
                Duration = Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, t.DurationMs))),
                IsCueVirtual = t.IsCueVirtual,
                ClipStart = Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, t.StartOffsetMs))),
                ClipEnd = Duration.FromTimeSpan(TimeSpan.FromMilliseconds(Math.Max(0L, t.EndOffsetMs))),
                FilePath = t.FilePath,
                ScriptAttachmentId = t.ScriptAttachmentId,
                StreamUri = SignUri($"{MediaRoot}/tracks/{Uri.EscapeDataString(t.Id)}", requiredUri, tickets),
            })
        );
        detail.Attachments.AddRange(
            work.Attachments.Select(a => new AudioAttachmentView
            {
                Id = a.Id,
                Kind = a.Kind,
                Title = a.Title,
                Format = a.Format,
                TrackId = a.TrackId,
                SizeBytes = a.SizeBytes,
                FileUri = SignUri($"{MediaRoot}/attachments/{Uri.EscapeDataString(a.Id)}", requiredUri, tickets),
            })
        );
        detail.CatalogLinks.AddRange(
            work.CatalogLinks.Select(link => new AudioCatalogLinkView
            {
                ProviderId = link.ProviderId,
                ExternalId = link.ExternalId,
                Title = link.Title,
                SourceUri = link.SourceUri,
                Released = link.ReleaseDate ?? string.Empty,
            })
        );
        detail.Observations.AddRange(
            (work.Observations ?? []).Select(obs => new AudioWorkObservationView
            {
                ConnectionId = obs.ConnectionId,
                Local = obs.Local,
                Provider = obs.Provider,
                ExternalId = obs.ExternalId,
                RootPath = obs.RootPath,
                Status = obs.Status,
                Label = obs.Label,
                Present = obs.Present,
            })
        );
        detail.OverriddenFields.AddRange(work.OverriddenFields ?? []);
        return detail;
    }

    public static AudioCatalogCandidate ToCandidate(AudioCatalogMetadata metadata) =>
        new()
        {
            ProviderId = metadata.ProviderId,
            ExternalId = metadata.ExternalId,
            Title = metadata.Title,
            AltTitle = metadata.AltTitle ?? string.Empty,
            SourceUri = metadata.SourceUri,
            Summary = metadata.Summary ?? string.Empty,
            Released = metadata.ReleaseDate ?? string.Empty,
            Category = metadata.Category ?? string.Empty,
            ReleaseCode = metadata.ReleaseCode ?? string.Empty,
            Circle = metadata.Circle ?? string.Empty,
            Composer = metadata.Composer ?? string.Empty,
        };

    private static string SignUri(string rawPath, string requiredUri, IMediaTicketService? tickets) =>
        tickets?.SignPath(rawPath, requiredUri) ?? rawPath;
}
