namespace LazyTuiHub.UniversalUi;

/// <summary>Available window width in device-independent pixels.</summary>
public enum WindowSizeClass
{
    /// <summary>Width below 600 DIP.</summary>
    Compact,

    /// <summary>Width from 600 to below 840 DIP.</summary>
    Medium,

    /// <summary>Width from 840 to below 1200 DIP.</summary>
    Expanded,

    /// <summary>Width of 1200 DIP or more.</summary>
    Large,
}
