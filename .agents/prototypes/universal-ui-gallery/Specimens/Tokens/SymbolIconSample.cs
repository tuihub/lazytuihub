using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Tokens;

internal sealed partial class SymbolIconSample : ObservableObject
{
    public UniversalSymbol[] Symbols { get; } =
        Enum.GetValues<UniversalSymbol>().Where(symbol => symbol != UniversalSymbol.None).ToArray();
    public SymbolIconSize[] Sizes { get; } = Enum.GetValues<SymbolIconSize>();

    [ObservableProperty]
    private UniversalSymbol symbol = UniversalSymbol.Search;

    [ObservableProperty]
    private SymbolIconSize size = SymbolIconSize.Regular;
}
