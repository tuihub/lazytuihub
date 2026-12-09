using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace LazyTuiHub.UniversalUi;

/// <summary>A standard read-only progress bar, with a default zero-to-one range and an explicit unknown-progress state.</summary>
public sealed partial class ProgressIndicator : ProgressBar
{
    private static readonly StyledProperty<bool> MotionReducedProperty = AvaloniaProperty.Register<
        ProgressIndicator,
        bool
    >("MotionReduced");

    static ProgressIndicator()
    {
        MaximumProperty.OverrideDefaultValue<ProgressIndicator>(1);
        IsIndeterminateProperty.OverrideDefaultValue<ProgressIndicator>(true);
    }

    protected override Type StyleKeyOverride => typeof(ProgressBar);

    public ProgressIndicator()
    {
        Classes.Add("universal-progress");
        this.Bind(MotionReducedProperty, new DynamicResourceExtension("UniversalReduceMotion"));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MotionReducedProperty)
            PseudoClasses.Set(":reduced-motion", GetValue(MotionReducedProperty));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ProgressIndicatorAutomationPeer(this);
}
