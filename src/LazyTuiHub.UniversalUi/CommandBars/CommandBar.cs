using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Metadata;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

/// <summary>Caller-ordered direct controls and a standard overflow menu.</summary>
/// <remarks>
/// Put Button or ActionButton controls in PrimaryItems and MenuItem or Separator controls in SecondaryItems.
/// The original controls retain their bindings, commands, parameters and CanExecute behavior.
/// Groups are explicit: narrow layouts scroll the primary strip without moving items into the menu.
/// Keyboard navigation and supplied HotKey gestures use the normal Avalonia Button/MenuItem lifecycle;
/// the bar does not register a separate set of window-wide shortcuts or derive keys from the visual design.
/// </remarks>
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
    private bool hasSecondaryItems;
    private FACommandBar? native;

    public CommandBar()
    {
        PrimaryItems.CollectionChanged += (_, _) => UpdateNativeItems();
        SecondaryItems.CollectionChanged += (_, _) =>
        {
            if (SecondaryItems.Count == 0)
                overflow.Hide();
            SetAndRaise(HasSecondaryItemsProperty, ref hasSecondaryItems, SecondaryItems.Count > 0);
        };
    }

    /// <summary>The actual controls displayed in caller order; long strips can scroll horizontally.</summary>
    [Content]
    public Controls PrimaryItems { get; } = [];

    /// <summary>The actual items of the overflow MenuFlyout, in caller order.</summary>
    public ItemCollection SecondaryItems => overflow.Items;

    public bool HasSecondaryItems => hasSecondaryItems;

    /// <summary>The accessible name and tooltip of the overflow trigger.</summary>
    public string OverflowLabel
    {
        get => GetValue(OverflowLabelProperty);
        set => SetValue(OverflowLabelProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ReleaseNativeItems();
        base.OnApplyTemplate(e);
        native = e.NameScope.Find<FACommandBar>("PART_NativeBar");
        UpdateNativeItems();
        if (e.NameScope.Find<Button>("PART_Overflow") is { } trigger)
            trigger.Flyout = overflow;
    }

    private void UpdateNativeItems()
    {
        if (native is null)
            return;
        ReleaseNativeItems();
        foreach (var item in PrimaryItems)
            native.PrimaryCommands.Add(new FACommandBarElementContainer { Content = item });
    }

    private void ReleaseNativeItems()
    {
        if (native is null)
            return;
        foreach (var item in native.PrimaryCommands.OfType<FACommandBarElementContainer>())
            item.Content = null;
        native.PrimaryCommands.Clear();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new CommandBarAutomationPeer(this);

    private sealed class CommandBarAutomationPeer(CommandBar owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ToolBar;

        protected override string GetClassNameCore() => nameof(CommandBar);
    }
}
