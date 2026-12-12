using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Games.V1;
using ProtoGameActivity = LazyTuiHub.Api.Games.V1.GameActivity;
using ProtoGameAvailability = LazyTuiHub.Api.Games.V1.GameAvailability;
using ProtoGameEntry = LazyTuiHub.Api.Games.V1.GameEntry;
using ProtoGameMetadata = LazyTuiHub.Api.Games.V1.GameMetadata;
using ProtoGameSession = LazyTuiHub.Api.Games.V1.GameSession;
using ProtoGameShelfItem = LazyTuiHub.Api.Games.V1.GameShelfItem;
using ProtoInstallationEvidence = LazyTuiHub.Api.Games.V1.InstallationEvidence;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal static class GamesProtoMapper
{
    public static GameProviderInfo ToProviderInfo(GameAccountProvider provider) =>
        new()
        {
            Id = provider.Id,
            UsesToken = provider.UsesToken,
            AutoSync = provider.SyncOnConnect,
            CredentialLabel = provider.CredentialLabel,
            LoginUri = provider.SignInPage.AbsoluteUri,
        };

    public static OfflineCatalogInfo ToOfflineCatalogInfo(SqliteGameProvider catalog) =>
        new()
        {
            ProviderId = catalog.ProviderId,
            DatabasePath = catalog.DatabasePath,
            Available = catalog.AvailableCatalog is not null,
        };

    public static GameScannerInfo ToScannerInfo(IInstallationScanner scanner) =>
        new()
        {
            Id = scanner.Id,
            DisplayName = scanner.Name,
            Description = scanner.Description,
        };

    public static GameOriginInfo ToOriginInfo(GameOrigin origin) =>
        new()
        {
            Id = origin.Id,
            Provider = origin.Provider,
            ExternalId = origin.ExternalId,
            Label = origin.Label,
            Local = origin.Local,
            Connected = origin.Connected,
            LastSyncTime = ParseTimestamp(origin.LastSync),
            Revision = origin.Revision,
        };

    public static GameOriginView ToOriginView(GameOrigin origin, int gameCount, bool hasNews) =>
        new()
        {
            Id = origin.Id,
            Provider = origin.Provider,
            ExternalId = origin.ExternalId,
            Label = origin.Label,
            Local = origin.Local,
            Connected = origin.Connected,
            LastSyncTime = ParseTimestamp(origin.LastSync),
            Revision = origin.Revision,
            GameCount = gameCount,
            HasNews = hasNews,
        };

    public static ProtoGameShelfItem ToShelfItem(GameShelfItem item)
    {
        var result = new ProtoGameShelfItem
        {
            Id = item.Id,
            Title = item.Title,
            AccountCount = item.Accounts,
            InstallationCount = item.Installations,
            CoverUri = item.Cover ?? string.Empty,
            IconUri = item.IconUrl ?? string.Empty,
            LastPlayTime = item.LastPlayed is { } played ? Timestamp.FromDateTimeOffset(played) : null,
            Released = item.Released ?? string.Empty,
            Developers = item.Developers ?? string.Empty,
            NeedsMatch = item.NeedsMatch,
            Summary = item.Summary,
        };
        if (item.TotalMinutes is { } totalMinutes)
            result.TotalMinutes = totalMinutes;
        result.Aliases.AddRange(item.Aliases);
        result.Categories.AddRange(item.Categories);
        result.Providers.AddRange(item.Providers);
        return result;
    }

    public static ProtoGameEntry ToGameEntry(GameEntry entry)
    {
        var result = new ProtoGameEntry { Id = entry.Id, Title = entry.Title };
        result.Categories.AddRange(entry.Categories);
        return result;
    }

    public static GameDetail ToGameDetail(GameDetails details, bool canEdit, bool hasNews)
    {
        var result = new GameDetail
        {
            Entry = ToGameEntry(details.Entry),
            CanEdit = canEdit,
            HasNews = hasNews,
        };
        result.Fields.AddRange(
            details.Fields.Select(field => new GameFieldView
            {
                Field = field.Name,
                Value = field.Value,
                Source = field.Source,
            })
        );
        foreach (var (key, value) in details.Overrides)
            result.Overrides[key] = value;
        result.Sources.AddRange(details.Sources.Select(ToGameMetadata));
        result.Sessions.AddRange(
            details.Sessions.Select(session => new ProtoGameSession
            {
                Device = session.Device,
                StartTime = Timestamp.FromDateTimeOffset(session.Start),
                Duration = Duration.FromTimeSpan(session.Duration),
            })
        );
        result.Availability.AddRange(details.Availability.Select(ToGameAvailability));
        return result;
    }

    public static ProtoGameMetadata ToGameMetadata(GameMetadata metadata)
    {
        var result = new ProtoGameMetadata
        {
            Provider = metadata.Provider,
            ExternalId = metadata.ExternalId,
            Title = metadata.Title,
            Uri = metadata.Url,
            Description = metadata.Description ?? string.Empty,
            ImageUri = metadata.ImageUrl ?? string.Empty,
            Released = metadata.ReleaseDate ?? string.Empty,
            AlternativeTitle = metadata.AlternativeTitle ?? string.Empty,
            SourceKind = metadata.SourceKind ?? string.Empty,
        };
        if (metadata.Developers is not null)
            result.Developers.AddRange(metadata.Developers);
        if (metadata.Publishers is not null)
            result.Publishers.AddRange(metadata.Publishers);
        if (metadata.OtherTitles is not null)
            result.OtherTitles.AddRange(metadata.OtherTitles);
        return result;
    }

    private static ProtoGameAvailability ToGameAvailability(GameAvailability availability) =>
        new()
        {
            Origin = availability.Origin,
            Provider = availability.Provider,
            Label = availability.Label,
            SourceId = availability.SourceId,
            Status = availability.Status,
            Location = availability.Location ?? string.Empty,
            Activity = availability.Activity is { } activity ? ToGameActivity(activity) : null,
            Installation = availability.Installation is { } installation ? ToInstallationEvidence(installation) : null,
        };

    private static ProtoGameActivity ToGameActivity(GameActivity activity)
    {
        var result = new ProtoGameActivity
        {
            LastPlayTime = activity.LastPlayed is { } played ? Timestamp.FromDateTimeOffset(played) : null,
            IconUri = activity.IconUrl ?? string.Empty,
        };
        if (activity.TotalMinutes is { } total)
            result.TotalMinutes = total;
        if (activity.RecentMinutes is { } recent)
            result.RecentMinutes = recent;
        foreach (var (platform, minutes) in activity.PlatformMinutes)
            result.PlatformMinutes[platform] = minutes;
        return result;
    }

    private static ProtoInstallationEvidence ToInstallationEvidence(InstallationEvidence evidence)
    {
        var result = new ProtoInstallationEvidence
        {
            Store = evidence.Store ?? string.Empty,
            Engine = evidence.Engine ?? string.Empty,
            TitleFile = evidence.TitleFile ?? string.Empty,
            Rule = evidence.Rule ?? string.Empty,
        };
        result.Signals.AddRange(evidence.Signals);
        result.Entries.AddRange(evidence.Entries);
        if (evidence.Hints is not null)
            foreach (var (key, value) in evidence.Hints)
                result.Hints[key] = value;
        return result;
    }

    private static Timestamp? ParseTimestamp(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp)
            ? Timestamp.FromDateTimeOffset(timestamp)
            : null;
}
