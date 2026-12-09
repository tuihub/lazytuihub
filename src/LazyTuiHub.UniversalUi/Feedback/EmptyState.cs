using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace LazyTuiHub.UniversalUi;

/// <summary>Caller-supplied empty-state guidance and actions, independent of collection or search behavior.</summary>
public sealed class EmptyState : TemplatedControl
{
    public static readonly StyledProperty<UniversalSymbol?> IconProperty = AvaloniaProperty.Register<
        EmptyState,
        UniversalSymbol?
    >(nameof(Icon));
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<EmptyState, string?>(
        nameof(Title)
    );
    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<EmptyState, string?>(
        nameof(Description)
    );
    public static readonly StyledProperty<Control?> PrimaryActionProperty = AvaloniaProperty.Register<
        EmptyState,
        Control?
    >(nameof(PrimaryAction));
    public static readonly StyledProperty<Control?> SecondaryActionProperty = AvaloniaProperty.Register<
        EmptyState,
        Control?
    >(nameof(SecondaryAction));

    public UniversalSymbol? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
    public Control? PrimaryAction
    {
        get => GetValue(PrimaryActionProperty);
        set => SetValue(PrimaryActionProperty, value);
    }
    public Control? SecondaryAction
    {
        get => GetValue(SecondaryActionProperty);
        set => SetValue(SecondaryActionProperty, value);
    }
}
