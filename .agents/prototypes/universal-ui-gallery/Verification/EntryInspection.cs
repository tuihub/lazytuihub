namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal sealed record EntryInspection(
    string Component,
    string Theme,
    double RequestedWidth,
    bool Passed,
    string? Image,
    IReadOnlyList<VerificationCheck> Checks,
    object? Evidence,
    string? Error = null
);
