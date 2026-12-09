namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal sealed record VerificationCheck(string Name, bool Passed, object? Expected = null, object? Actual = null);
