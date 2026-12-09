using System.Windows.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GameCatalogItemViewModel(
    CatalogKey Key,
    string Title,
    string Description,
    ICommand LinkCommand,
    ICommand UnlinkCommand,
    bool IsLinked = false
)
{
    public string LinkText => IsLinked ? "Refresh" : "Link";

    public static GameCatalogItemViewModel FromMetadata(
        GameMetadata metadata,
        ICommand link,
        ICommand unlink,
        bool isLinked = false
    ) =>
        new(
            new(metadata.Provider, metadata.ExternalId),
            metadata.Title,
            string.Join(
                " · ",
                new[]
                {
                    metadata.AlternativeTitle,
                    metadata.ReleaseDate,
                    LibraryText.Name(metadata.Provider) + " · " + metadata.ExternalId,
                }.Where(value => !string.IsNullOrWhiteSpace(value))
            ),
            link,
            unlink,
            isLinked
        );

    public static GameCatalogItemViewModel FromKey(CatalogKey key, ICommand link, ICommand unlink) =>
        new(
            key,
            LibraryText.Name(key.Provider) + " · " + key.Id,
            "Suggested from installation evidence or linked catalog IDs",
            link,
            unlink
        );
}
