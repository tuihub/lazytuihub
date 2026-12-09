namespace LazyTuiHub.Plugin.TuiHub.Games;

public sealed record InstallationScan(IReadOnlyList<PlatformGame> Games, IReadOnlyList<ScanGap> Unreadable);
