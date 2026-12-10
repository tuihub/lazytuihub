using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;

namespace LazyTuiHub.UniversalUi;

public sealed partial class CommandBar
{
    private const double OverflowTriggerWidth = 36;
    private const int MaterialCompactCap = 2;
    private const int MacCompactCap = 3;

    private void RecomputeOverflow()
    {
        RecordMeasuredWidths();
        var eligible = PrimaryItems.Where(IsCallerVisible).ToList();
        var hasExplicitSecondary = HasVisibleSecondary();
        var nextOverflow = AutoOverflow ? SelectOverflowItems(eligible, hasExplicitSecondary) : [];
        ApplyHiddenStates(nextOverflow);
        RebuildOverflowMenu(nextOverflow, hasExplicitSecondary);
    }

    private void RecordMeasuredWidths()
    {
        foreach (var control in PrimaryItems)
        {
            if (hiddenPrimary.ContainsKey(control) || !control.IsVisible)
                continue;
            var width = control.DesiredSize.Width > 0 ? control.DesiredSize.Width : control.Bounds.Width;
            if (width > 0)
                measuredWidths[control] = width;
        }
    }

    private bool IsCallerVisible(Control control)
    {
        if (!hiddenPrimary.ContainsKey(control))
            return control.IsVisible;
        var baseVisible = control.GetBaseValue(IsVisibleProperty);
        return !baseVisible.HasValue || baseVisible.Value;
    }

    private List<Button> SelectOverflowItems(List<Control> eligible, bool hasExplicitSecondary)
    {
        var maxCount = ResolveMaxVisiblePrimaryItems();
        var available =
            double.IsFinite(lastAvailableWidth) && lastAvailableWidth > 0
                ? lastAvailableWidth + WidthTolerance
                : double.PositiveInfinity;
        var kept = new List<Control>(eligible);
        var overflowed = new HashSet<Button>();
        var triggerWidth = ActualOverflowTriggerWidth();
        var reserve = hasExplicitSecondary ? triggerWidth + ItemSpacing : 0;
        if (kept.Count <= maxCount && TotalWidth(kept) + reserve <= available)
            return [];

        reserve = triggerWidth + ItemSpacing;
        foreach (var candidate in OverflowCandidates(kept))
        {
            if (kept.Count <= maxCount && TotalWidth(kept) + reserve <= available)
                break;
            kept.Remove(candidate);
            overflowed.Add(candidate);
        }
        return eligible.OfType<Button>().Where(overflowed.Contains).ToList();
    }

    private double ActualOverflowTriggerWidth()
    {
        if (overflowTrigger is null)
            return OverflowTriggerWidth;
        var width =
            overflowTrigger.DesiredSize.Width > 0 ? overflowTrigger.DesiredSize.Width : overflowTrigger.Bounds.Width;
        return width > 0 ? width : OverflowTriggerWidth;
    }

    private int ResolveMaxVisiblePrimaryItems()
    {
        if (MaxVisiblePrimaryItems is { } explicitCap)
            return Math.Max(0, explicitCap);
        if (viewportClass != WindowSizeClass.Compact)
            return int.MaxValue;
        var design = UniversalStyles.TryGetDesign(this, out var active) ? active : UniversalDesign.Fluent;
        return design switch
        {
            UniversalDesign.Material => MaterialCompactCap,
            UniversalDesign.MacOS => MacCompactCap,
            _ => int.MaxValue,
        };
    }

    private double TotalWidth(List<Control> controls)
    {
        if (controls.Count == 0)
            return 0;
        double sum = 0;
        foreach (var control in controls)
            sum += measuredWidths.GetValueOrDefault(control);
        return sum + Math.Max(0, controls.Count - 1) * ItemSpacing;
    }

    private static IEnumerable<Button> OverflowCandidates(List<Control> controls)
    {
        var buttons = controls.OfType<Button>().Where(CanOverflow).Reverse().ToArray();
        return buttons
            .Where(button => button is not ActionButton { Emphasis: ActionEmphasis.Prominent })
            .Concat(buttons.Where(button => button is ActionButton { Emphasis: ActionEmphasis.Prominent }));
    }

    private static bool CanOverflow(Button button) => button.Flyout is null;

    private void ApplyHiddenStates(List<Button> nextOverflow)
    {
        var target = nextOverflow.ToHashSet<Control>();
        updatingOverflow = true;
        try
        {
            foreach (var shown in hiddenPrimary.Keys.Where(item => !target.Contains(item)).ToArray())
            {
                hiddenPrimary[shown].Dispose();
                hiddenPrimary.Remove(shown);
            }
            foreach (var item in nextOverflow.Where(item => !hiddenPrimary.ContainsKey(item)))
                hiddenPrimary[item] = item.SetValue(IsVisibleProperty, false, BindingPriority.Animation)!;
        }
        finally
        {
            updatingOverflow = false;
        }
    }

    private void ReleaseHiddenPrimary()
    {
        updatingOverflow = true;
        try
        {
            foreach (var lease in hiddenPrimary.Values)
                lease.Dispose();
            hiddenPrimary.Clear();
        }
        finally
        {
            updatingOverflow = false;
        }
    }

    private void RebuildOverflowMenu(List<Button> nextOverflow, bool hasExplicitSecondary)
    {
        var changed = secondaryDirty || !overflowedPrimary.SequenceEqual(nextOverflow);
        if (changed)
        {
            secondaryDirty = false;
            overflowedPrimary.Clear();
            overflowedPrimary.AddRange(nextOverflow);
            overflow.Items.Clear();
            foreach (var button in nextOverflow)
                overflow.Items.Add(CreateOverflowProxy(button));
            if (nextOverflow.Count > 0 && hasExplicitSecondary)
                overflow.Items.Add(new Separator());
            foreach (var item in SecondaryItems)
                overflow.Items.Add(item);
        }
        var visible = nextOverflow.Count > 0 || hasExplicitSecondary;
        if (!visible)
            overflow.Hide();
        SetAndRaise(HasSecondaryItemsProperty, ref hasSecondaryItems, visible);
    }

    private bool HasVisibleSecondary() =>
        SecondaryItems.Any(item => item is not Separator && (item is not Control control || control.IsVisible));

    private static MenuItem CreateOverflowProxy(Button source)
    {
        MenuItem item = source is ActionButton { Confirmation: { } confirmation }
            ? new ActionMenuItem { Confirmation = confirmation }
            : new MenuItem();
        item.Header = ResolveLabel(source);
        item.IsEnabled = source.IsEnabled;
        if (source is ActionButton { Icon: { } symbol })
            item.Icon = new SymbolIcon { Symbol = symbol, Size = SymbolIconSize.Inline };
        if (source.Command is not null)
        {
            item.Command = source.Command;
            item.CommandParameter = source.CommandParameter;
        }
        else
        {
            item.Click += (_, _) => source.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        return item;
    }

    private static string ResolveLabel(Button source)
    {
        if (source.Content is string text && !string.IsNullOrWhiteSpace(text))
            return text;
        if (AutomationProperties.GetName(source) is { Length: > 0 } accessible)
            return accessible;
        if (ToolTip.GetTip(source) is string tip && !string.IsNullOrWhiteSpace(tip))
            return tip;
        return "Action";
    }
}
