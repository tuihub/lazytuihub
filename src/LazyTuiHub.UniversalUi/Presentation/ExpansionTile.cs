using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace LazyTuiHub.UniversalUi;

/// <summary>A native design expander with four header slots and ordinary Avalonia content.</summary>
public sealed partial class ExpansionTile : ContentControl
{
    public static readonly StyledProperty<object?> LeadingProperty = ListTile.LeadingProperty.AddOwner<ExpansionTile>();
    public static readonly StyledProperty<object?> TitleProperty = ListTile.TitleProperty.AddOwner<ExpansionTile>();
    public static readonly StyledProperty<object?> DescriptionProperty =
        ListTile.DescriptionProperty.AddOwner<ExpansionTile>();
    public static readonly StyledProperty<object?> TrailingProperty =
        ListTile.TrailingProperty.AddOwner<ExpansionTile>();
    public static readonly StyledProperty<bool> IsExpandedProperty = AvaloniaProperty.Register<ExpansionTile, bool>(
        nameof(IsExpanded),
        defaultBindingMode: BindingMode.TwoWay
    );
    private static readonly StyledProperty<bool> MotionReducedProperty = AvaloniaProperty.Register<ExpansionTile, bool>(
        "MotionReduced"
    );

    private ListTile? header;
    private Expander? nativeExpander;
    private IDisposable? motionOverride;

    static ExpansionTile() =>
        TemplateProperty.OverrideDefaultValue<ExpansionTile>(new FuncControlTemplate<ExpansionTile>(BuildTemplate));

    public ExpansionTile() => this.Bind(MotionReducedProperty, new DynamicResourceExtension("UniversalReduceMotion"));

    public object? Leading
    {
        get => GetValue(LeadingProperty);
        set => SetValue(LeadingProperty, value);
    }
    public object? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public object? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
    public object? Trailing
    {
        get => GetValue(TrailingProperty);
        set => SetValue(TrailingProperty, value);
    }
    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MotionReducedProperty)
            ApplyMotionPreference();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ExpansionTileAutomationPeer(this);

    private void SetNativeExpander(Expander expander)
    {
        motionOverride?.Dispose();
        motionOverride = null;
        nativeExpander = expander;
        ApplyMotionPreference();
    }

    private void ApplyMotionPreference()
    {
        motionOverride?.Dispose();
        motionOverride =
            nativeExpander is not null && GetValue(MotionReducedProperty)
                ? nativeExpander.SetValue(Expander.ContentTransitionProperty, null, BindingPriority.Animation)
                : null;
    }
}
