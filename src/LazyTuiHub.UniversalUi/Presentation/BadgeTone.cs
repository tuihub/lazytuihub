namespace LazyTuiHub.UniversalUi;

/// <summary>Semantic visual tone for a <see cref="Badge"/>.</summary>
public enum BadgeTone
{
    /// <summary>Subtle neutral tint for counts, tags, and routine metadata.</summary>
    Neutral,

    /// <summary>Elevated opaque surface with hairline border, suitable for overlays on artwork.</summary>
    Elevated,

    /// <summary>Accent-tinted emphasis.</summary>
    Accent,

    /// <summary>Positive / connected status.</summary>
    Success,

    /// <summary>Attention / needs-action status.</summary>
    Warning,

    /// <summary>Error / destructive status.</summary>
    Danger,
}
