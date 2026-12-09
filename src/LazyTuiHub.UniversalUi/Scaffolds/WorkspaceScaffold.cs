using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>A persistent navigation, content, inspector and modal form workspace.</summary>
/// <remarks>Window size classes use the owning TopLevel width. Resizing retains the slot controls and their drafts.</remarks>
public sealed partial class WorkspaceScaffold : TemplatedControl
{
    public static readonly StyledProperty<WorkspaceLayoutMode> LayoutModeProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        WorkspaceLayoutMode
    >(nameof(LayoutMode), WorkspaceLayoutMode.NavigatorContentInspector);
    public static readonly StyledProperty<Control?> SubNavigationProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        Control?
    >(nameof(SubNavigation), null);
    public static readonly StyledProperty<double> SubNavigationWidthProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        double
    >(nameof(SubNavigationWidth), 228);
    public static readonly StyledProperty<Control?> ContentProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        Control?
    >(nameof(Content), null);
    public static readonly StyledProperty<double> ContentMasterWidthProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        double
    >(nameof(ContentMasterWidth), double.NaN);
    public static readonly StyledProperty<double> ExpandedContentMasterWidthProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        double
    >(nameof(ExpandedContentMasterWidth), double.NaN);
    public static readonly StyledProperty<Control?> InspectorProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        Control?
    >(nameof(Inspector), null);
    public static readonly StyledProperty<GridLength> InspectorWidthProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        GridLength
    >(nameof(InspectorWidth), new GridLength(400));
    public static readonly StyledProperty<bool> IsInspectorOpenProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        bool
    >(nameof(IsInspectorOpen), false, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> KeepInspectorVisibleProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        bool
    >(nameof(KeepInspectorVisible), false);
    public static readonly StyledProperty<string> BackLabelProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        string
    >(nameof(BackLabel), "Back");
    public static readonly StyledProperty<Control?> DrawerProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        Control?
    >(nameof(Drawer), null);
    public static readonly StyledProperty<bool> IsDrawerOpenProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        bool
    >(nameof(IsDrawerOpen), false, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> IsDrawerBusyProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        bool
    >(nameof(IsDrawerBusy), false);
    public static readonly StyledProperty<bool> IsSubNavigationDrawerOpenProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        bool
    >(nameof(IsSubNavigationDrawerOpen), false, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> CompactStartsAtNavigationProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        bool
    >(nameof(CompactStartsAtNavigation), false);
    public static readonly StyledProperty<ICommand?> CloseDrawerCommandProperty = AvaloniaProperty.Register<
        WorkspaceScaffold,
        ICommand?
    >(nameof(CloseDrawerCommand), null);
    public static readonly DirectProperty<WorkspaceScaffold, WindowSizeClass> SizeClassProperty =
        AvaloniaProperty.RegisterDirect<WorkspaceScaffold, WindowSizeClass>(nameof(SizeClass), control =>
            control.SizeClass
        );
    private WindowSizeClass sizeClass;
    public WindowSizeClass SizeClass => sizeClass;

    static WorkspaceScaffold() =>
        TemplateProperty.OverrideDefaultValue<WorkspaceScaffold>(
            new FuncControlTemplate<WorkspaceScaffold>((owner, _) => owner.BuildTemplate())
        );

    public WorkspaceScaffold() => ScaffoldViewport.Observe(this, value =>
        {
            SetAndRaise(SizeClassProperty, ref sizeClass, value);
            UpdateLayoutState();
        });

    public WorkspaceLayoutMode LayoutMode
    {
        get => GetValue(LayoutModeProperty);
        set => SetValue(LayoutModeProperty, value);
    }
    public Control? SubNavigation
    {
        get => GetValue(SubNavigationProperty);
        set => SetValue(SubNavigationProperty, value);
    }
    public double SubNavigationWidth
    {
        get => GetValue(SubNavigationWidthProperty);
        set => SetValue(SubNavigationWidthProperty, value);
    }

    [Content]
    public Control? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <summary>NaN lets content expand; a finite width fixes the master and gives the remaining space to the inspector.</summary>
    public double ContentMasterWidth
    {
        get => GetValue(ContentMasterWidthProperty);
        set => SetValue(ContentMasterWidthProperty, value);
    }

    /// <summary>Overrides ContentMasterWidth at Expanded size; NaN uses the regular master width.</summary>
    public double ExpandedContentMasterWidth
    {
        get => GetValue(ExpandedContentMasterWidthProperty);
        set => SetValue(ExpandedContentMasterWidthProperty, value);
    }
    public Control? Inspector
    {
        get => GetValue(InspectorProperty);
        set => SetValue(InspectorProperty, value);
    }
    public GridLength InspectorWidth
    {
        get => GetValue(InspectorWidthProperty);
        set => SetValue(InspectorWidthProperty, value);
    }
    public bool IsInspectorOpen
    {
        get => GetValue(IsInspectorOpenProperty);
        set => SetValue(IsInspectorOpenProperty, value);
    }

    /// <summary>Keeps an empty or populated inspector beside the content at Expanded and Large sizes.</summary>
    public bool KeepInspectorVisible
    {
        get => GetValue(KeepInspectorVisibleProperty);
        set => SetValue(KeepInspectorVisibleProperty, value);
    }
    public string BackLabel
    {
        get => GetValue(BackLabelProperty);
        set => SetValue(BackLabelProperty, value);
    }
    public Control? Drawer
    {
        get => GetValue(DrawerProperty);
        set => SetValue(DrawerProperty, value);
    }
    public bool IsDrawerOpen
    {
        get => GetValue(IsDrawerOpenProperty);
        set => SetValue(IsDrawerOpenProperty, value);
    }
    public bool IsDrawerBusy
    {
        get => GetValue(IsDrawerBusyProperty);
        set => SetValue(IsDrawerBusyProperty, value);
    }
    public bool IsSubNavigationDrawerOpen
    {
        get => GetValue(IsSubNavigationDrawerOpenProperty);
        set => SetValue(IsSubNavigationDrawerOpenProperty, value);
    }
    public bool CompactStartsAtNavigation
    {
        get => GetValue(CompactStartsAtNavigationProperty);
        set => SetValue(CompactStartsAtNavigationProperty, value);
    }
    public ICommand? CloseDrawerCommand
    {
        get => GetValue(CloseDrawerCommandProperty);
        set => SetValue(CloseDrawerCommandProperty, value);
    }
}
