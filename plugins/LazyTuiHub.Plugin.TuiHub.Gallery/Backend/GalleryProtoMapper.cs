using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Gallery.V1;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class GalleryProtoMapper
{
    private static readonly string MediaPrefix = $"/api/plugins/{PluginProject.Id}/media";

    public static GalleryOriginInfo ToOriginInfo(GalleryOriginRecord record) =>
        new()
        {
            Id = record.Id,
            Scanner = record.Scanner,
            RootPath = record.RootPath,
            Label = record.Label,
            LastSyncTime = record.LastSyncedAt.HasValue
                ? Timestamp.FromDateTimeOffset(record.LastSyncedAt.Value)
                : null,
            AssetCount = record.AssetCount,
            Local = record.Local,
            Connected = record.Connected,
            ExternalId = record.ExternalId,
        };

    public static GalleryCatalogHit ToCatalogHit(GalleryCatalogMetadata hit)
    {
        var proto = new GalleryCatalogHit
        {
            Provider = hit.ProviderId,
            ExternalId = hit.ExternalId,
            Title = hit.Title,
            Creator = hit.Creator ?? string.Empty,
            Category = hit.Category ?? string.Empty,
            SourceUri = hit.SourceUri,
            Summary = hit.Summary ?? string.Empty,
            CaptureTime = hit.CapturedAt.HasValue ? Timestamp.FromDateTimeOffset(hit.CapturedAt.Value) : null,
            ContentMd5 = hit.ContentMd5 ?? string.Empty,
        };
        if (hit.Tags is not null)
            proto.Tags.AddRange(hit.Tags);
        return proto;
    }

    public static GalleryItemSummary ToItemSummary(
        GalleryItemRecord item,
        GalleryStore store,
        IMediaTicketService? tickets
    )
    {
        var cover = item.Pages.Count > 0 ? item.Pages[0] : null;
        var requiredUri = store.ResourceUriForItem(item.Id);
        var summary = new GalleryItemSummary
        {
            Id = item.Id,
            Category = item.Category,
            Title = item.Title,
            Creator = item.Creator,
            SourceUri = item.SourceUri,
            GameId = item.GameId,
            GameTitle = item.GameTitle,
            ExternalHint = item.ExternalHint,
            Favorite = item.Favorite,
            Rating = item.Rating,
            PageCount = item.Pages.Count,
            Width = cover?.Width ?? 0,
            Height = cover?.Height ?? 0,
            AspectBucket = cover?.AspectBucket ?? "square",
            Format = cover?.Format ?? string.Empty,
            SizeBytes = cover?.SizeBytes ?? 0,
            DominantColor = cover?.DominantColor ?? "#2E3440",
            ThumbnailUri = cover is not null ? SignThumbnail(cover.Id, requiredUri, tickets) : string.Empty,
            OriginalUri = cover is not null ? SignOriginal(cover.Id, requiredUri, tickets) : string.Empty,
            CaptureTime = item.CapturedAt.HasValue ? Timestamp.FromDateTimeOffset(item.CapturedAt.Value) : null,
            CreateTime = Timestamp.FromDateTimeOffset(item.CreatedAt),
            Present = item.HasLocal || item.HasOnline,
            MatchedPageIndex = item.MatchedPageIndex,
            HasLocal = item.HasLocal,
            HasOnline = item.HasOnline,
            NeedsMatch = item.NeedsMatch,
        };
        summary.Tags.AddRange(item.Tags);
        return summary;
    }

    public static GalleryItemDetail ToItemDetail(
        GalleryItemRecord item,
        GalleryStore store,
        IMediaTicketService? tickets
    )
    {
        var requiredUri = store.ResourceUriForItem(item.Id);
        var detail = new GalleryItemDetail
        {
            Summary = ToItemSummary(item, store, tickets),
            Notes = item.Notes,
            CanEdit = store.CanEditItem(item.Id),
        };
        detail.Pages.AddRange(item.Pages.Select(page => ToAssetView(page, requiredUri, tickets)));
        detail.CatalogLinks.AddRange(
            (item.CatalogLinks ?? []).Select(link =>
            {
                var proto = new GalleryCatalogLinkView
                {
                    Provider = link.Provider,
                    ExternalId = link.ExternalId,
                    Title = link.Title,
                    Creator = link.Creator,
                    Category = link.Category,
                    SourceUri = link.SourceUri,
                    Summary = link.Summary,
                    ImportTime = Timestamp.FromDateTimeOffset(link.ImportedAt),
                };
                proto.Tags.AddRange(link.Tags);
                return proto;
            })
        );
        detail.AccountObservations.AddRange(
            (item.AccountObservations ?? []).Select(obs => new GalleryAccountObservationView
            {
                ConnectionId = obs.ConnectionId,
                Provider = obs.Provider,
                ExternalId = obs.ExternalId,
                Status = obs.Status,
                Label = obs.Label,
                SourceUri = obs.SourceUri,
                Present = obs.Present,
            })
        );
        detail.OverriddenFields.AddRange(item.OverriddenFields ?? []);
        return detail;
    }

    private static GalleryAssetView ToAssetView(
        GalleryAssetRecord asset,
        string requiredUri,
        IMediaTicketService? tickets
    )
    {
        var view = new GalleryAssetView
        {
            Id = asset.Id,
            PageIndex = asset.PageIndex,
            Sha256 = asset.Sha256,
            Md5 = asset.Md5,
            Width = asset.Width,
            Height = asset.Height,
            AspectBucket = asset.AspectBucket,
            Format = asset.Format,
            SizeBytes = asset.SizeBytes,
            DominantColor = asset.DominantColor,
            Caption = asset.Caption,
            ThumbnailUri = SignThumbnail(asset.Id, requiredUri, tickets),
            OriginalUri = SignOriginal(asset.Id, requiredUri, tickets),
            CaptureTime = asset.CapturedAt.HasValue ? Timestamp.FromDateTimeOffset(asset.CapturedAt.Value) : null,
        };
        view.Observations.AddRange(
            asset.Observations.Select(obs => new GalleryObservationView
            {
                OriginId = obs.OriginId,
                Device = obs.Device,
                Path = obs.Path,
                Present = obs.Present,
                Provider = obs.Provider,
                ExternalId = obs.ExternalId,
            })
        );
        return view;
    }

    public static SearchGalleryCatalogResponse SliceCatalogHits(
        GalleryCatalogMetadata[] allHits,
        int pageSize,
        string? pageToken
    )
    {
        if (pageSize < 0)
            throw RpcErrors.Create(StatusCode.InvalidArgument, "INVALID_PAGE_SIZE", "Page size cannot be negative.");
        var startIndex = 0;
        if (
            !string.IsNullOrEmpty(pageToken)
            && !int.TryParse(pageToken, NumberStyles.None, CultureInfo.InvariantCulture, out startIndex)
        )
            throw RpcErrors.Create(StatusCode.InvalidArgument, "INVALID_PAGE_TOKEN", "The page token is invalid.");

        var takeCount = pageSize > 0 ? pageSize : allHits.Length;
        var reply = new SearchGalleryCatalogResponse();
        foreach (var hit in allHits.Skip(startIndex).Take(takeCount))
            reply.Hits.Add(ToCatalogHit(hit));
        if (takeCount > 0 && startIndex + takeCount < allHits.Length)
            reply.NextPageToken = (startIndex + takeCount).ToString(CultureInfo.InvariantCulture);
        return reply;
    }

    private static string SignThumbnail(string assetId, string requiredUri, IMediaTicketService? tickets)
    {
        var raw = $"{MediaPrefix}/thumbnails/{Uri.EscapeDataString(assetId)}";
        return tickets?.SignPath(raw, requiredUri) ?? raw;
    }

    private static string SignOriginal(string assetId, string requiredUri, IMediaTicketService? tickets)
    {
        var raw = $"{MediaPrefix}/originals/{Uri.EscapeDataString(assetId)}";
        return tickets?.SignPath(raw, requiredUri) ?? raw;
    }
}
