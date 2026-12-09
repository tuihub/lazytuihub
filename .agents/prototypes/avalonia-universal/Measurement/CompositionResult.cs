namespace AvaloniaUniversal.Measurement;

internal sealed record CompositionResult(bool Passed, string OutputDirectory, int CheckCount, string? Error);
