using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>Caller-ordered direct controls and a standard overflow menu.</summary>
public sealed class CommandBar : TemplatedControl
{
    public static readonly DirectProperty<CommandBar, Controls> PrimaryItemsProperty = AvaloniaProperty.RegisterDirect<
        CommandBar,
        Controls
    >(nameof(PrimaryItems), bar => bar.PrimaryItems);

    public static readonly DirectProperty<CommandBar, bool> HasSecondaryItemsProperty = AvaloniaProperty.RegisterDirect<
        CommandBar,
        bool
    >(nameof(HasSecondaryItems), bar => bar.HasSecondaryItems);

    public static readonly StyledProperty<string> OverflowLabelProperty = AvaloniaProperty.Register<CommandBar, string>(
        nameof(OverflowLabel),
        "More actions"
    );

    private readonly MenuFlyout overflow = new() { Placement = PlacementMode.BottomEdgeAlignedRight };
    private readonly List<Control> observedSecondary = [];
    private bool hasSecondaryItems;

    public CommandBar()
    {
        SecondaryItems.CollectionChanged += SecondaryItemsChanged;
    }

    [Content]
    public Controls PrimaryItems { get; } = [];

    public ItemCollection SecondaryItems => overflow.Items;

    public bool HasSecondaryItems => hasSecondaryItems;

    public string OverflowLabel
    {
        get => GetValue(OverflowLabelProperty);
        set => SetValue(OverflowLabelProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<Button>("PART_Overflow") is { } trigger)
            trigger.Flyout = overflow;
        UpdateSecondaryVisibility();
    }

    private void SecondaryItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var control in observedSecondary)
            control.PropertyChanged -= SecondaryItemPropertyChanged;
        observedSecondary.Clear();
        foreach (var control in SecondaryItems.OfType<Control>())
        {
            control.PropertyChanged += SecondaryItemPropertyChanged;
            observedSecondary.Add(control);
        }
        UpdateSecondaryVisibility();
    }

    private void SecondaryItemPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
            UpdateSecondaryVisibility();
    }

    private void UpdateSecondaryVisibility()
    {
        var visible = SecondaryItems.Any(item => item is not Separator && (item is not Control c || c.IsVisible));
        if (!visible)
            overflow.Hide();
        SetAndRaise(HasSecondaryItemsProperty, ref hasSecondaryItems, visible);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new CommandBarAutomationPeer(this);

    private sealed class CommandBarAutomationPeer(CommandBar owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ToolBar;

        protected override string GetClassNameCore() => nameof(CommandBar);
    }
}
