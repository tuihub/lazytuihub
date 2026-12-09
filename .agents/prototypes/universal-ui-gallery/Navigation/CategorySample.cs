using System.Windows.Input;
using LazyTuiHub.UniversalUi.Gallery.Catalog;

namespace LazyTuiHub.UniversalUi.Gallery.Navigation;

internal sealed record CategorySample(IReadOnlyList<GalleryEntry> Entries, ICommand NavigateCommand);
