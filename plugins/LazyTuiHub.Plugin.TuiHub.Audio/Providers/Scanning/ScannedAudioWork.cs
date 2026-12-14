namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed record ScannedAudioWork(
    string RootPath,
    string Category,
    string Title,
    string AltTitle,
    string ReleaseCode,
    string Circle,
    string Composer,
    string ReleaseDate,
    string PreferredVariant,
    string CoverPath,
    string Provider,
    string ExternalId,
    string GameId,
    string GameTitle,
    IReadOnlyList<string> VoiceActors,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ScannedAudioTrack> Tracks,
    IReadOnlyList<ScannedAudioAttachment> Attachments
);
