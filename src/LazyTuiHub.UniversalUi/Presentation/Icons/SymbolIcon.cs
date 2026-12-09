using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Data;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace LazyTuiHub.UniversalUi;

/// <summary>A decorative semantic icon; its containing action or view supplies the accessible label.</summary>
[PseudoClasses(":inline", ":large")]
public sealed class SymbolIcon : PathIcon
{
    public static readonly StyledProperty<UniversalSymbol> SymbolProperty = AvaloniaProperty.Register<
        SymbolIcon,
        UniversalSymbol
    >(nameof(Symbol));

    public static readonly StyledProperty<SymbolIconSize> SizeProperty = AvaloniaProperty.Register<
        SymbolIcon,
        SymbolIconSize
    >(nameof(Size));

    private BindingExpressionBase? symbolBinding;

    public UniversalSymbol Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    public SymbolIconSize Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SymbolProperty)
        {
            symbolBinding?.Dispose();
            symbolBinding = null;
            if (Symbol == UniversalSymbol.None)
                ClearValue(DataProperty);
            else
                symbolBinding = this.Bind(DataProperty, new DynamicResourceExtension($"UniversalIcon.{Symbol}"));
        }
        else if (change.Property == SizeProperty)
        {
            PseudoClasses.Set(":inline", Size == SymbolIconSize.Inline);
            PseudoClasses.Set(":large", Size == SymbolIconSize.Large);
        }
    }
}
