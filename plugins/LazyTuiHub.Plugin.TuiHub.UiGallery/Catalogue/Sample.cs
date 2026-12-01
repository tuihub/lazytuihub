using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal sealed record Sample(
    string Id,
    string Title,
    Type Contract,
    string Purpose,
    Func<UiQuery, IReadOnlyList<UiComponentSection>> Build,
    string Aliases = "",
    Func<IWorkspacePage>? Open = null
);
