using System.Collections;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;

namespace LazyTuiHub.UniversalUi;

/// <summary>A titled group of navigation items inside a <see cref="NavigationList"/>.</summary>
public sealed class NavigationSection : TemplatedControl
{
    public static readonly StyledProperty<string?> HeaderProperty = AvaloniaProperty.Register<
        NavigationSection,
        string?
    >(nameof(Header));
    public static readonly StyledProperty<Control?> HeaderAccessoryProperty = AvaloniaProperty.Register<
        NavigationSection,
        Control?
    >(nameof(HeaderAccessory));
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty = AvaloniaProperty.Register<
        NavigationSection,
        IEnumerable?
    >(nameof(ItemsSource));
    public static readonly StyledProperty<IDataTemplate?> ItemTemplateProperty = AvaloniaProperty.Register<
        NavigationSection,
        IDataTemplate?
    >(nameof(ItemTemplate));
    public static readonly StyledProperty<string?> AccessibleListNameProperty = AvaloniaProperty.Register<
        NavigationSection,
        string?
    >(nameof(AccessibleListName));

    private ListBox? listBox;
    private Grid? headerBar;
    private TextBlock? headerText;
    private ContentControl? accessoryHost;
    private object? pendingSelection;

    static NavigationSection() =>
        TemplateProperty.OverrideDefaultValue<NavigationSection>(
            new FuncControlTemplate<NavigationSection>((owner, _) => owner.BuildTemplate())
        );

    public string? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public Control? HeaderAccessory
    {
        get => GetValue(HeaderAccessoryProperty);
        set => SetValue(HeaderAccessoryProperty, value);
    }

    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public IDataTemplate? ItemTemplate
    {
        get => GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }

    /// <summary>Optional accessible name for the underlying ListBox; defaults to <see cref="Header"/>.</summary>
    public string? AccessibleListName
    {
        get => GetValue(AccessibleListNameProperty);
        set => SetValue(AccessibleListNameProperty, value);
    }

    internal Action<NavigationSection, object>? OnItemSelected { get; set; }

    internal object? CurrentSelection => listBox?.SelectedItem;

    internal bool SelectItem(object? item)
    {
        if (item is null)
        {
            pendingSelection = null;
            if (listBox is not null)
                listBox.SelectedItem = null;
            return false;
        }
        if (ContainsItem(item))
        {
            pendingSelection = item;
            if (listBox is not null)
                listBox.SelectedItem = item;
            return true;
        }
        pendingSelection = null;
        if (listBox is not null)
            listBox.SelectedItem = null;
        return false;
    }

    internal void ClearSelection()
    {
        pendingSelection = null;
        if (listBox is not null)
            listBox.SelectedItem = null;
    }

    private StackPanel BuildTemplate()
    {
        headerText = new TextBlock
        {
            Classes = { "caption", "universal-nav-section-title" },
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.TextProperty] = new TemplateBinding(HeaderProperty),
        };
        accessoryHost = new ContentControl
        {
            Classes = { "universal-nav-section-accessory" },
            VerticalAlignment = VerticalAlignment.Center,
            [!ContentControl.ContentProperty] = new TemplateBinding(HeaderAccessoryProperty),
        };
        Grid.SetColumn(accessoryHost, 1);
        headerBar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Classes = { "universal-nav-section-header" },
            Children = { headerText, accessoryHost },
        };
        listBox = new ListBox
        {
            Classes = { "universal-nav-section-list" },
            [!ItemsControl.ItemsSourceProperty] = new TemplateBinding(ItemsSourceProperty),
            [!ItemsControl.ItemTemplateProperty] = new TemplateBinding(ItemTemplateProperty),
        };
        listBox.SelectionChanged += OnListSelectionChanged;
        return new StackPanel { Classes = { "universal-nav-section" }, Children = { headerBar, listBox } };
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        UpdateChrome();
        if (listBox is not null && pendingSelection is not null && ContainsItem(pendingSelection))
            listBox.SelectedItem = pendingSelection;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == HeaderProperty
            || change.Property == HeaderAccessoryProperty
            || change.Property == AccessibleListNameProperty
        )
            UpdateChrome();
    }

    private void UpdateChrome()
    {
        if (headerBar is null || headerText is null || accessoryHost is null || listBox is null)
            return;
        var hasHeader = !string.IsNullOrEmpty(Header);
        var hasAccessory = HeaderAccessory is not null;
        headerText.IsVisible = hasHeader;
        accessoryHost.IsVisible = hasAccessory;
        headerBar.IsVisible = hasHeader || hasAccessory;
        var listName = AccessibleListName ?? Header;
        if (!string.IsNullOrEmpty(listName))
            AutomationProperties.SetName(listBox, listName);
    }

    private void OnListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (listBox?.SelectedItem is { } selected)
            OnItemSelected?.Invoke(this, selected);
    }

    private bool ContainsItem(object target)
    {
        if (ItemsSource is null)
            return false;
        foreach (var candidate in ItemsSource)
        {
            if (Equals(candidate, target))
                return true;
        }
        return false;
    }
}
