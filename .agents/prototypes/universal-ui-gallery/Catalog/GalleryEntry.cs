namespace LazyTuiHub.UniversalUi.Gallery.Catalog;

internal sealed record GalleryEntry(
    string Id,
    string Group,
    string Title,
    string Summary,
    UniversalSymbol Symbol,
    object Sample,
    string AxamlSource,
    string ModelSource,
    bool IsCategory = false
)
{
    public bool HasSource => AxamlSource.Length > 0;

    public string CompactTitle =>
        Id switch
        {
            "symbol-icon" => "Symbols",
            "app-shell-scaffold" => "App shell",
            "workspace-scaffold" => "Workspace",
            "page-scaffold" => "Page",
            "drawer-form-scaffold" => "Drawer form",
            "action-button" => "Action button",
            "command-bar" => "Commands",
            "confirmation" => "Confirm",
            "search-field" => "Search",
            "token-field" => "Tokens",
            "interactive-card" => "Interactive card",
            "list-tile" => "List tile",
            "expansion-tile" => "Expansion",
            "segmented-selector" => "Segments",
            "aspect-ratio-box" => "Aspect ratio",
            "remote-image" => "Image",
            "auto-height-grid" => "Grid layout",
            "status-banner" => "Status",
            "toast-host" => "Toast",
            "empty-state" => "Empty state",
            "progress-indicator" => "Progress",
            _ => Title,
        };

    public override string ToString() => Title;
}
