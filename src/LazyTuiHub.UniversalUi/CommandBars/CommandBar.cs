using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Metadata;
using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

/// <summary>Unstyled adaptive toolbar with caller-ordered primary actions and design-aware overflow into a menu.</summary>
public sealed partial class CommandBar : TemplatedControl
{
    public static readonly DirectProperty<CommandBar, Controls> PrimaryItemsProperty = AvaloniaProperty.RegisterDirect<
        CommandBar,
        Controls
    >(nameof(PrimaryItems), bar => bar.PrimaryItems);

    public static readonly DirectProperty<CommandBar, bool> HasSecondaryItemsProperty = AvaloniaProperty.RegisterDirect<
        CommandBar,
        bool
    >(nameof(HasSecondaryItems), bar => bar.HasSecondaryItems);

    public static readonly DirectProperty<CommandBar, double> ItemSpacingProperty = AvaloniaProperty.RegisterDirect<
        CommandBar,
        double
    >(nameof(ItemSpacing), bar => bar.ItemSpacing);

    public static readonly StyledProperty<string> OverflowLabelProperty = AvaloniaProperty.Register<CommandBar, string>(
        nameof(OverflowLabel),
        "More actions"
    );

    public static readonly StyledProperty<bool> AutoOverflowProperty = AvaloniaProperty.Register<CommandBar, bool>(
        nameof(AutoOverflow),
        true
    );

    public static readonly StyledProperty<int?> MaxVisiblePrimaryItemsProperty = AvaloniaProperty.Register<
        CommandBar,
        int?
    >(nameof(MaxVisiblePrimaryItems));

    private const double MacSpacing = 6;
    private const double DefaultSpacing = 8;
    private const double WidthTolerance = 0.5;

    private readonly MenuFlyout overflow = new() { Placement = PlacementMode.BottomEdgeAlignedRight };
    private readonly List<Control> observedPrimary = [];
    private readonly List<Control> observedSecondary = [];
    private readonly Dictionary<Control, double> measuredWidths = [];
    private readonly Dictionary<Control, IDisposable> hiddenPrimary = [];
    private readonly List<Button> overflowedPrimary = [];
    private Button? overflowTrigger;
    private double lastAvailableWidth = double.PositiveInfinity;
    private bool hasSecondaryItems;
    private double itemSpacing = DefaultSpacing;
    private WindowSizeClass viewportClass = WindowSizeClass.Expanded;
    private bool overflowUpdateScheduled;
    private bool updatingOverflow;
    private bool secondaryDirty = true;

    public CommandBar()
    {
        PrimaryItems.CollectionChanged += PrimaryItemsChanged;
        SecondaryItems.CollectionChanged += SecondaryItemsChanged;
        ScaffoldViewport.Observe(this, sizeClass =>
        {
            viewportClass = sizeClass;
            ScheduleOverflowUpdate();
        });
    }

    [Content]
    public Controls PrimaryItems { get; } = [];

    public AvaloniaList<object> SecondaryItems { get; } = [];

    public bool HasSecondaryItems => hasSecondaryItems;

    public double ItemSpacing => itemSpacing;

    public string OverflowLabel
    {
        get => GetValue(OverflowLabelProperty);
        set => SetValue(OverflowLabelProperty, value);
    }

    /// <summary>When true, overflowing command buttons fold into the overflow menu using design-appropriate thresholds.</summary>
    public bool AutoOverflow
    {
        get => GetValue(AutoOverflowProperty);
        set => SetValue(AutoOverflowProperty, value);
    }

    /// <summary>Optional explicit maximum number of visible primary items; when null, design defaults apply.</summary>
    public int? MaxVisiblePrimaryItems
    {
        get => GetValue(MaxVisiblePrimaryItemsProperty);
        set => SetValue(MaxVisiblePrimaryItemsProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        overflowTrigger = e.NameScope.Find<Button>("PART_Overflow");
        if (overflowTrigger is not null)
            overflowTrigger.Flyout = overflow;
        UpdateDesignSpacing();
        RecomputeOverflow();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = availableSize.Width;
        if (!AreClose(width, lastAvailableWidth))
        {
            lastAvailableWidth = width;
            ScheduleOverflowUpdate();
        }
        return base.MeasureOverride(availableSize);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateDesignSpacing();
        ScheduleOverflowUpdate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ReleaseHiddenPrimary();
        secondaryDirty = true;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AutoOverflowProperty || change.Property == MaxVisiblePrimaryItemsProperty)
            ScheduleOverflowUpdate();
    }

    private static bool AreClose(double a, double b) =>
        (double.IsInfinity(a) && double.IsInfinity(b)) || Math.Abs(a - b) <= WidthTolerance;

    protected override AutomationPeer OnCreateAutomationPeer() => new CommandBarAutomationPeer(this);

    private void UpdateDesignSpacing()
    {
        var spacing =
            UniversalStyles.TryGetDesign(this, out var design) && design == UniversalDesign.MacOS
                ? MacSpacing
                : DefaultSpacing;
        SetAndRaise(ItemSpacingProperty, ref itemSpacing, spacing);
    }

    private void PrimaryItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var control in observedPrimary)
            control.PropertyChanged -= PrimaryItemPropertyChanged;
        observedPrimary.Clear();
        var active = PrimaryItems.ToHashSet();
        foreach (var stale in measuredWidths.Keys.Where(item => !active.Contains(item)).ToArray())
            measuredWidths.Remove(stale);
        foreach (var stale in hiddenPrimary.Keys.Where(item => !active.Contains(item)).ToArray())
        {
            hiddenPrimary[stale].Dispose();
            hiddenPrimary.Remove(stale);
        }
        foreach (var control in PrimaryItems)
        {
            control.PropertyChanged += PrimaryItemPropertyChanged;
            observedPrimary.Add(control);
        }
        ScheduleOverflowUpdate();
    }

    private void PrimaryItemPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!updatingOverflow && (e.Property == IsVisibleProperty || e.Property == BoundsProperty))
            ScheduleOverflowUpdate();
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
        secondaryDirty = true;
        RecomputeOverflow();
    }

    private void SecondaryItemPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
        {
            secondaryDirty = true;
            RecomputeOverflow();
        }
    }

    private void ScheduleOverflowUpdate()
    {
        if (overflowUpdateScheduled)
            return;
        overflowUpdateScheduled = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                overflowUpdateScheduled = false;
                RecomputeOverflow();
            },
            DispatcherPriority.Loaded
        );
    }

    private sealed class CommandBarAutomationPeer(CommandBar owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ToolBar;

        protected override string GetClassNameCore() => nameof(CommandBar);
    }
}
