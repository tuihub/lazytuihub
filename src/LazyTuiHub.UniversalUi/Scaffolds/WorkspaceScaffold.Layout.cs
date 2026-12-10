using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

public sealed partial class WorkspaceScaffold
{
    private const int InspectorColumn = 2;
    private const int WorkspaceColumns = 3;
    private const double MediumDrawerWidth = 400;
    private const double ExpandedDrawerWidth = 420;
    private const double LargeDrawerWidth = 440;
    private const double StandaloneSubNavMinWidth = 700;
    private const double ThreePaneSubNavMinWidth = 960;
    private const double MinMasterWidth = 260;
    private const double MaxMasterRatio = 0.45;

    private readonly HashSet<Control> registeredPageToggleHosts = [];
    private readonly ICommand openSubNavigationCommand;
    private ScaffoldOverlaySession? drawerScope;
    private ScaffoldOverlaySession? navigationScope;
    private ScaffoldParts.IShellNavigationHost? attachedShellHost;
    private ScaffoldParts.IToggleOwner? registeredBackBarOwner;
    private Control? inspectorOrigin;
    private bool mergedToShell;
    private bool inspectorPushed;
    private bool wasNavigationInline;
    private bool wasInspectorInlineOpen;
    private bool hasInitializedLayout;
    private WindowSizeClass? lastSizeClass;

    public WorkspaceScaffold()
    {
        openSubNavigationCommand = new ScaffoldParts.Command(() =>
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, true)
        );
        ScaffoldViewport.Observe(this, value =>
        {
            SetAndRaise(SizeClassProperty, ref sizeClass, value);
            UpdateLayoutState(animate: false);
        });
    }

    void ScaffoldParts.IToggleOwner.RegisterPageToggleHost(Control page)
    {
        if (registeredPageToggleHosts.Add(page))
            UpdateFallbackNavigationBar();
    }

    void ScaffoldParts.IToggleOwner.UnregisterPageToggleHost(Control page)
    {
        if (registeredPageToggleHosts.Remove(page))
            UpdateFallbackNavigationBar();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AddHandler(KeyDownEvent, NavigateBack, RoutingStrategies.Bubble);
        AddHandler(KeyDownEvent, DrawerKeyDown, RoutingStrategies.Tunnel);
        SyncShellNavigationHost();
        UpdateLayoutState(animate: false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        RemoveHandler(KeyDownEvent, NavigateBack);
        RemoveHandler(KeyDownEvent, DrawerKeyDown);
        ScaffoldOverlaySession.End(ref drawerScope);
        ScaffoldOverlaySession.End(ref navigationScope);
        if (navInlineSpacer is not null)
            ScaffoldAnimator.Cancel(navInlineSpacer);
        if (inspectorPane is not null)
            ScaffoldAnimator.Cancel(inspectorPane);
        UnregisterBackBarToggleHost();
        DetachFromShellHost();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == IsInspectorOpenProperty && change.GetNewValue<bool>())
            inspectorOrigin = ScaffoldParts.Focused(this);
        base.OnPropertyChanged(change);
        if (change.Property == SubNavigationProperty || change.Property == ScaffoldParts.ShellHostProperty)
            SyncShellNavigationHost();
        if (
            change.Property == ScaffoldParts.NavigationVisibleProperty
            || change.Property == ScaffoldParts.NavigationCommandProperty
            || change.Property == ScaffoldParts.NavigationIconProperty
            || change.Property == ScaffoldParts.NavigationLabelProperty
        )
            SyncBackBarNavigationButton();
        if (change.Property.OwnerType == typeof(WorkspaceScaffold) || change.Property == BoundsProperty)
        {
            var animateChange =
                hasInitializedLayout
                && (
                    change.Property == IsInspectorOpenProperty
                    || change.Property == IsDrawerOpenProperty
                    || change.Property == IsSubNavigationDrawerOpenProperty
                );
            UpdateLayoutState(animate: animateChange);
        }
        if (
            change.Property == IsInspectorOpenProperty
            && !change.GetNewValue<bool>()
            && !ScaffoldParts.RestoreFocus(inspectorOrigin)
            && contentHost is not null
        )
            ScaffoldParts.FocusFirst(contentHost);
    }

    private void SyncShellNavigationHost()
    {
        if (navigationHost is null)
            return;
        var host = GetValue(ScaffoldParts.ShellHostProperty);
        var shouldMerge = host is { IsMergedMode: true } && SubNavigation is not null;
        if (shouldMerge)
        {
            if (navigationHost.Content is not null)
                navigationHost.Content = null;
            if (!ReferenceEquals(attachedShellHost, host))
                attachedShellHost?.DetachSubNavigation(this);
            attachedShellHost = host;
            mergedToShell = true;
            ClearLocalToggleOverrides();
            host!.AttachSubNavigation(this, SubNavigation);
        }
        else
        {
            DetachFromShellHost();
            mergedToShell = false;
            if (!ReferenceEquals(navigationHost.Content, SubNavigation))
                navigationHost.Content = SubNavigation;
            ApplyLocalToggleOverrides();
        }
        SyncBackBarNavigationButton();
    }

    private void DetachFromShellHost()
    {
        if (attachedShellHost is not null)
        {
            attachedShellHost.DetachSubNavigation(this);
            attachedShellHost = null;
        }
        mergedToShell = false;
    }

    private void ApplyLocalToggleOverrides()
    {
        if (contentColumn is null)
            return;
        contentColumn.SetValue(ScaffoldParts.ToggleOwnerProperty, this);
        contentColumn.SetValue(ScaffoldParts.NavigationCommandProperty, openSubNavigationCommand);
        contentColumn.SetValue(ScaffoldParts.NavigationIconProperty, UniversalSymbol.SidebarLeft);
        contentColumn.SetValue(ScaffoldParts.NavigationLabelProperty, DefaultNavigationLabel);
    }

    private void ClearLocalToggleOverrides()
    {
        if (contentColumn is null)
            return;
        contentColumn.ClearValue(ScaffoldParts.ToggleOwnerProperty);
        contentColumn.ClearValue(ScaffoldParts.NavigationVisibleProperty);
        contentColumn.ClearValue(ScaffoldParts.NavigationCommandProperty);
        contentColumn.ClearValue(ScaffoldParts.NavigationIconProperty);
        contentColumn.ClearValue(ScaffoldParts.NavigationLabelProperty);
    }

    private void UpdateLayoutState(bool animate = true)
    {
        if (columns is null)
            return;
        if (IsDrawerOpen && IsSubNavigationDrawerOpen)
        {
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, false);
            return;
        }
        var attached = TopLevel.GetTopLevel(this) is not null;
        var firstLayout = lastSizeClass is null && attached;
        if (attached)
            lastSizeClass = SizeClass;
        if (
            firstLayout
            && !mergedToShell
            && SizeClass == WindowSizeClass.Compact
            && CompactStartsAtNavigation
            && SubNavigation is not null
        )
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, true);
        var inspection =
            Inspector is not null
            && (IsInspectorOpen || (KeepInspectorVisible && SizeClass >= WindowSizeClass.Expanded));
        var pushed = inspection && SizeClass < WindowSizeClass.Expanded;
        var inline = IsNavigationInline(inspection);
        var shouldAnimate = animate && hasInitializedLayout;
        ArrangeColumns(inspection, pushed, shouldAnimate);
        ArrangeNavigation(inline, shouldAnimate);
        ArrangeDrawer();
        UpdateInspectorFocus(pushed, shouldAnimate);
        UpdateBackBarToggleHost(pushed);
        UpdateFallbackNavigationBar(inline, pushed);
        hasInitializedLayout = true;
    }

    private bool IsNavigationInline(bool inspection)
    {
        if (mergedToShell || SubNavigation is null)
            return false;
        var width = ResolveAvailableWidth();
        if (!inspection)
            return width >= StandaloneSubNavMinWidth || SizeClass >= WindowSizeClass.Expanded;
        if (LayoutMode != WorkspaceLayoutMode.NavigatorContentInspector)
            return false;
        return width >= ThreePaneSubNavMinWidth || (Bounds.Width <= 0 && SizeClass == WindowSizeClass.Large);
    }

    private double ResolveAvailableWidth()
    {
        if (Bounds.Width > 0)
            return Bounds.Width;
        return TopLevel.GetTopLevel(this)?.ClientSize.Width ?? 0;
    }

    private void ArrangeColumns(bool inspection, bool pushed, bool animate)
    {
        var available = ResolveAvailableWidth();
        var masterWidth =
            SizeClass == WindowSizeClass.Expanded && double.IsFinite(ExpandedContentMasterWidth)
                ? ExpandedContentMasterWidth
                : ContentMasterWidth;
        if (double.IsFinite(masterWidth) && available > 0)
            masterWidth = Math.Min(masterWidth, Math.Max(MinMasterWidth, available * MaxMasterRatio));
        var fixedMaster = !pushed && inspection && double.IsFinite(masterWidth);

        columns!.ColumnDefinitions[1].Width = fixedMaster ? new GridLength(masterWidth) : GridLength.Star;
        ArrangeInspectorPane(inspection, pushed, fixedMaster, animate);
        contentColumn!.IsVisible = !pushed;
        Grid.SetColumn(inspectorPane!, pushed ? 1 : InspectorColumn);
        backBar!.IsVisible = pushed;
        SyncBackBarNavigationButton();
    }

    private void ArrangeInspectorPane(bool inspection, bool pushed, bool fixedMaster, bool animate)
    {
        var inlineInspectorOpen = inspection && !pushed;
        var fixedPixelInspector = !fixedMaster && InspectorWidth.IsAbsolute;
        if (fixedPixelInspector && !pushed)
        {
            columns!.ColumnDefinitions[InspectorColumn].Width = GridLength.Auto;
            var targetWidth = inlineInspectorOpen ? InspectorWidth.Value : 0;
            var animateInspector = animate && inlineInspectorOpen != wasInspectorInlineOpen;
            ScaffoldAnimator.AnimateInlineWidth(inspectorPane!, targetWidth, animateInspector);
            wasInspectorInlineOpen = inlineInspectorOpen;
            return;
        }
        ScaffoldAnimator.Cancel(inspectorPane!);
        inspectorPane!.Width = double.NaN;
        inspectorPane.IsVisible = inspection;
        inspectorPane.IsHitTestVisible = inspection;
        if (inlineInspectorOpen)
            columns!.ColumnDefinitions[InspectorColumn].Width = fixedMaster ? GridLength.Star : InspectorWidth;
        else
            columns!.ColumnDefinitions[InspectorColumn].Width = new GridLength(0);
        wasInspectorInlineOpen = inlineInspectorOpen;
    }

    private void ArrangeNavigation(bool inline, bool animate)
    {
        if (mergedToShell)
        {
            ScaffoldOverlaySession.End(ref navigationScope);
            ScaffoldAnimator.Cancel(navInlineSpacer!);
            navInlineSpacer!.Width = 0;
            navInlineSpacer.IsVisible = false;
            navigationLayer!.IsVisible = false;
            wasNavigationInline = false;
            return;
        }
        var overlay = SubNavigation is not null && !inline && IsSubNavigationDrawerOpen;
        var inlineTarget = inline ? SubNavigationWidth : 0;
        var animateInline = animate && !overlay && inline != wasNavigationInline;
        var animatingInline = ScaffoldAnimator.AnimateInlineWidth(navInlineSpacer!, inlineTarget, animateInline, () =>
        {
            if (!overlay && inlineTarget <= 0)
                navigationLayer!.IsVisible = false;
        });
        wasNavigationInline = inline;

        Grid.SetColumnSpan(navigationLayer!, overlay ? WorkspaceColumns : 1);
        const double compactScrimMargin = 48;
        const double maxCompactNavigationWidth = 320;
        var overlayWidth =
            SizeClass == WindowSizeClass.Compact
                ? Math.Min(Math.Max(Bounds.Width - compactScrimMargin, SubNavigationWidth), maxCompactNavigationWidth)
                : SubNavigationWidth;
        navigationSurface!.Width = overlay ? Math.Min(Bounds.Width, overlayWidth) : SubNavigationWidth;
        navigationSurface.HorizontalAlignment =
            !overlay && inlineTarget <= 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        navigationScrim!.IsVisible = overlay;
        if (!overlay)
        {
            var keepVisibleWhileCollapsing = animatingInline && inlineTarget <= 0;
            navigationLayer!.IsVisible = inline || keepVisibleWhileCollapsing;
            navigationLayer.IsHitTestVisible = inline;
        }
        contentColumn!.SetValue(ScaffoldParts.NavigationVisibleProperty, SubNavigation is not null && !inline);
        ScaffoldOverlaySession.Update(
            ref navigationScope,
            overlay,
            navigationLayer!,
            navigationSurface,
            navigationScrim,
            direction: -1,
            hideOverlayOnClose: !inline
        );
    }

    private void ArrangeDrawer()
    {
        var open = Drawer is not null && IsDrawerOpen;
        var width = SizeClass switch
        {
            WindowSizeClass.Compact => Bounds.Width,
            WindowSizeClass.Medium => MediumDrawerWidth,
            WindowSizeClass.Expanded => ExpandedDrawerWidth,
            _ => LargeDrawerWidth,
        };
        drawerSurface!.Width = Math.Min(Bounds.Width, width);
        ScaffoldOverlaySession.Update(
            ref drawerScope,
            open,
            drawerLayer!,
            drawerSurface,
            drawerScrim,
            direction: 1,
            hideOverlayOnClose: true
        );
    }

    private void UpdateInspectorFocus(bool pushed, bool animate)
    {
        if (pushed == inspectorPushed)
            return;
        inspectorPushed = pushed;
        if (animate)
        {
            if (pushed && inspectorPane is not null)
                ScaffoldAnimator.AnimatePushTransition(inspectorPane, forward: true);
            else if (!pushed && contentColumn is not null)
                ScaffoldAnimator.AnimatePushTransition(contentColumn, forward: false);
        }
        if (!pushed)
            return;
        inspectorOrigin ??= ScaffoldParts.Focused(this);
        Dispatcher.UIThread.Post(
            () =>
            {
                if (inspectorPushed && inspectorHost is not null)
                    ScaffoldParts.FocusFirst(inspectorHost);
            },
            DispatcherPriority.Loaded
        );
    }

    private void UpdateBackBarToggleHost(bool pushed)
    {
        var owner = mergedToShell ? GetValue(ScaffoldParts.ToggleOwnerProperty) : null;
        if (pushed && owner is not null && backBar is not null)
        {
            if (!ReferenceEquals(registeredBackBarOwner, owner))
            {
                UnregisterBackBarToggleHost();
                registeredBackBarOwner = owner;
                owner.RegisterPageToggleHost(backBar);
            }
        }
        else
        {
            UnregisterBackBarToggleHost();
        }
    }

    private void UnregisterBackBarToggleHost()
    {
        if (registeredBackBarOwner is not null && backBar is not null)
            registeredBackBarOwner.UnregisterPageToggleHost(backBar);
        registeredBackBarOwner = null;
    }

    private void UpdateFallbackNavigationBar(bool? explicitInline = null, bool? explicitPushed = null)
    {
        if (fallbackNavBar is null)
            return;
        if (mergedToShell || SubNavigation is null)
        {
            fallbackNavBar.IsVisible = false;
            return;
        }
        var inspection =
            Inspector is not null
            && (IsInspectorOpen || (KeepInspectorVisible && SizeClass >= WindowSizeClass.Expanded));
        var inline = explicitInline ?? IsNavigationInline(inspection);
        var pushed = explicitPushed ?? (inspection && SizeClass < WindowSizeClass.Expanded);
        var pageHostsToggle = registeredPageToggleHosts.Any(page => page.IsEffectivelyVisible);
        fallbackNavBar.IsVisible = !inline && !pushed && !pageHostsToggle;
    }

    private void RequestCloseDrawer()
    {
        if (IsDrawerBusy)
            return;
        if (CloseDrawerCommand is { } command)
        {
            if (command.CanExecute(null))
                command.Execute(null);
        }
        else
            SetCurrentValue(IsDrawerOpenProperty, false);
    }

    private void CloseNavigation() => SetCurrentValue(IsSubNavigationDrawerOpenProperty, false);

    private void NavigationReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Source is Visual source && source.GetSelfAndVisualAncestors().OfType<ListBoxItem>().Any())
            CloseNavigation();
    }

    private void NavigateBack(object? sender, KeyEventArgs e)
    {
        if (!ScaffoldParts.IsBack(e) || TextInputComposition.IsComposing(ScaffoldParts.Focused(this)))
            return;
        if (IsDrawerOpen)
            return;
        if (IsSubNavigationDrawerOpen)
            CloseNavigation();
        else if (inspectorPushed)
            SetCurrentValue(IsInspectorOpenProperty, false);
        else if (
            !mergedToShell
            && CompactStartsAtNavigation
            && SizeClass == WindowSizeClass.Compact
            && SubNavigation is not null
        )
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, true);
        else
            return;
        e.Handled = true;
    }

    private void DrawerKeyDown(object? sender, KeyEventArgs e)
    {
        if (
            IsDrawerOpen
            && (
                e.Key == Key.Escape
                || (OperatingSystem.IsMacOS() && e.Key == Key.OemPeriod && e.KeyModifiers == KeyModifiers.Meta)
            )
        )
        {
            if (TextInputComposition.IsComposing(ScaffoldParts.Focused(this)))
                return;
            RequestCloseDrawer();
            e.Handled = true;
        }
    }
}
