namespace LazyTuiHub.UniversalUi;

/// <summary>Common body framing and scrolling layouts provided by <see cref="PageScaffold"/>.</summary>
public enum PageBodyLayout
{
    /// <summary>Body fills the remaining space directly (for virtualized lists, grids, or split views).</summary>
    Fill,

    /// <summary>Body fills the remaining space with standard page padding and no outer ScrollViewer.</summary>
    Padded,

    /// <summary>ScrollViewer with an edge-aligned scrollbar and standard page padding.</summary>
    Scrollable,

    /// <summary>ScrollViewer with an edge-aligned scrollbar, page padding, and a left-aligned bounded column.</summary>
    Form,

    /// <summary>ScrollViewer with an edge-aligned scrollbar, page padding, and a centered bounded column.</summary>
    Reading,
}
