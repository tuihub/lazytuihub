namespace AvaloniaUniversal.Measurement;

public sealed record SceneResult(
    string Design,
    string Variant,
    bool Passed,
    string OutputDirectory,
    int CheckCount,
    string? Error
);
