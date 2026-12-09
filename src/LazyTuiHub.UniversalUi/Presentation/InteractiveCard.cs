using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;

namespace LazyTuiHub.UniversalUi;

/// <summary>A command button styled as an entire card. Selection is supplied by the collection or view model.</summary>
public sealed class InteractiveCard : Button
{
    public static readonly StyledProperty<bool> IsSelectedProperty = AvaloniaProperty.Register<InteractiveCard, bool>(
        nameof(IsSelected)
    );

    protected override Type StyleKeyOverride => typeof(Button);

    public InteractiveCard() => Classes.Add("universal-interactive-card");

    public bool IsSelected
    {
        get => GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSelectedProperty)
            PseudoClasses.Set(":selected", IsSelected);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new InteractiveCardAutomationPeer(this);

    private sealed class InteractiveCardAutomationPeer(InteractiveCard owner) : ButtonAutomationPeer(owner)
    {
        protected override string? GetItemStatusCore() => owner.IsSelected ? "Selected" : base.GetItemStatusCore();
    }
}
