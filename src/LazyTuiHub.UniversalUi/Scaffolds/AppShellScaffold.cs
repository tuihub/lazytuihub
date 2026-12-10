using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>Design-specific top-level navigation over the caller's original destination objects.</summary>
public sealed partial class AppShellScaffold
    : TemplatedControl,
        ScaffoldParts.IShellNavigationHost,
        ScaffoldParts.IToggleOwner
{
    public static readonly StyledProperty<IEnumerable?> DestinationsProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        IEnumerable?
    >(nameof(Destinations), null);
    public static readonly StyledProperty<IEnumerable?> FooterDestinationsProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        IEnumerable?
    >(nameof(FooterDestinations), null);
    public static readonly StyledProperty<object?> SelectedDestinationProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        object?
    >(nameof(SelectedDestination), null, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<IDataTemplate?> DestinationTemplateProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        IDataTemplate?
    >(nameof(DestinationTemplate), null);
    public static readonly StyledProperty<IDataTemplate?> CompactDestinationTemplateProperty =
        AvaloniaProperty.Register<AppShellScaffold, IDataTemplate?>(nameof(CompactDestinationTemplate), null);
    public static readonly StyledProperty<BindingBase?> DestinationLabelBindingProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        BindingBase?
    >(nameof(DestinationLabelBinding), null);
    public static readonly StyledProperty<BindingBase?> DestinationIconBindingProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        BindingBase?
    >(nameof(DestinationIconBinding), null);
    public static readonly StyledProperty<object?> FooterAccessoryProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        object?
    >(nameof(FooterAccessory), null);
    public static readonly StyledProperty<object?> CompactFooterAccessoryProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        object?
    >(nameof(CompactFooterAccessory));
    public static readonly StyledProperty<object?> GlobalBannerProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        object?
    >(nameof(GlobalBanner), null);
    public static readonly StyledProperty<object?> ContentProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        object?
    >(nameof(Content), null);
    public static readonly StyledProperty<bool> IsPaneOpenProperty = AvaloniaProperty.Register<AppShellScaffold, bool>(
        nameof(IsPaneOpen),
        false,
        defaultBindingMode: BindingMode.TwoWay
    );
    public static readonly StyledProperty<bool> MergeWorkspaceNavigationProperty = AvaloniaProperty.Register<
        AppShellScaffold,
        bool
    >(nameof(MergeWorkspaceNavigation), true);
    public static readonly DirectProperty<AppShellScaffold, WindowSizeClass> SizeClassProperty =
        AvaloniaProperty.RegisterDirect<AppShellScaffold, WindowSizeClass>(nameof(SizeClass), control =>
            control.SizeClass
        );
    public static readonly DirectProperty<AppShellScaffold, bool> CanTogglePaneProperty =
        AvaloniaProperty.RegisterDirect<AppShellScaffold, bool>(nameof(CanTogglePane), control =>
            control.CanTogglePane
        );
    private bool canTogglePane = true;
    private WindowSizeClass sizeClass;
    public WindowSizeClass SizeClass => sizeClass;

    /// <summary>False when the current design uses a fixed navigation rail or bottom bar.</summary>
    public bool CanTogglePane => canTogglePane;

    static AppShellScaffold() =>
        TemplateProperty.OverrideDefaultValue<AppShellScaffold>(
            new FuncControlTemplate<AppShellScaffold>((owner, _) => owner.BuildTemplate())
        );

    public AppShellScaffold() => ScaffoldViewport.Observe(this, value =>
        {
            SetAndRaise(SizeClassProperty, ref sizeClass, value);
            UpdateLayoutState();
        });

    public IEnumerable? Destinations
    {
        get => GetValue(DestinationsProperty);
        set => SetValue(DestinationsProperty, value);
    }
    public IEnumerable? FooterDestinations
    {
        get => GetValue(FooterDestinationsProperty);
        set => SetValue(FooterDestinationsProperty, value);
    }
    public object? SelectedDestination
    {
        get => GetValue(SelectedDestinationProperty);
        set => SetValue(SelectedDestinationProperty, value);
    }
    public IDataTemplate? DestinationTemplate
    {
        get => GetValue(DestinationTemplateProperty);
        set => SetValue(DestinationTemplateProperty, value);
    }
    public IDataTemplate? CompactDestinationTemplate
    {
        get => GetValue(CompactDestinationTemplateProperty);
        set => SetValue(CompactDestinationTemplateProperty, value);
    }

    /// <summary>A binding evaluated against each original destination, used for its accessible label.</summary>
    [AssignBinding]
    [InheritDataTypeFromItems(nameof(Destinations))]
    public BindingBase? DestinationLabelBinding
    {
        get => GetValue(DestinationLabelBindingProperty);
        set => SetValue(DestinationLabelBindingProperty, value);
    }

    /// <summary>A binding to a UniversalSymbol on each original destination.</summary>
    [AssignBinding]
    [InheritDataTypeFromItems(nameof(Destinations))]
    public BindingBase? DestinationIconBinding
    {
        get => GetValue(DestinationIconBindingProperty);
        set => SetValue(DestinationIconBindingProperty, value);
    }
    public object? FooterAccessory
    {
        get => GetValue(FooterAccessoryProperty);
        set => SetValue(FooterAccessoryProperty, value);
    }

    /// <summary>A compact, accessibly named version of the footer actions for a rail or compact app bar.</summary>
    public object? CompactFooterAccessory
    {
        get => GetValue(CompactFooterAccessoryProperty);
        set => SetValue(CompactFooterAccessoryProperty, value);
    }
    public object? GlobalBanner
    {
        get => GetValue(GlobalBannerProperty);
        set => SetValue(GlobalBannerProperty, value);
    }

    [Content]
    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }
    public bool IsPaneOpen
    {
        get => GetValue(IsPaneOpenProperty);
        set => SetValue(IsPaneOpenProperty, value);
    }

    /// <summary>When true, Fluent and macOS merge the active workspace's SubNavigation beneath its Level-1 header.</summary>
    public bool MergeWorkspaceNavigation
    {
        get => GetValue(MergeWorkspaceNavigationProperty);
        set => SetValue(MergeWorkspaceNavigationProperty, value);
    }
}
