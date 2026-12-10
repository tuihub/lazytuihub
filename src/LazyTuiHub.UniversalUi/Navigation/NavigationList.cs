using System.Collections.Specialized;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>Grouped single-selection sidebar list that coordinates mutually exclusive <see cref="NavigationSection"/> items.</summary>
public sealed class NavigationList : TemplatedControl
{
    public static readonly StyledProperty<string?> HeaderProperty = AvaloniaProperty.Register<NavigationList, string?>(
        nameof(Header)
    );
    public static readonly StyledProperty<object?> SelectedItemProperty = AvaloniaProperty.Register<
        NavigationList,
        object?
    >(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<Control?> FooterProperty = AvaloniaProperty.Register<
        NavigationList,
        Control?
    >(nameof(Footer));
    public static readonly StyledProperty<bool> IsScrollableProperty = AvaloniaProperty.Register<NavigationList, bool>(
        nameof(IsScrollable),
        true
    );

    private readonly List<NavigationSection> attachedSections = [];
    private TextBlock? titleText;
    private StackPanel? sectionsPanel;
    private ScrollViewer? scrollViewer;
    private Border? footerHost;
    private bool syncingSelection;
    private bool embedded;

    static NavigationList() =>
        TemplateProperty.OverrideDefaultValue<NavigationList>(
            new FuncControlTemplate<NavigationList>((owner, _) => owner.BuildTemplate())
        );

    public NavigationList()
    {
        Sections.CollectionChanged += SectionsChanged;
    }

    [Content]
    public AvaloniaList<NavigationSection> Sections { get; } = [];

    public string? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public Control? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    public bool IsScrollable
    {
        get => GetValue(IsScrollableProperty);
        set => SetValue(IsScrollableProperty, value);
    }

    private Grid BuildTemplate()
    {
        titleText = new TextBlock
        {
            Classes = { "page-title", "universal-nav-list-title" },
            [!TextBlock.TextProperty] = new TemplateBinding(HeaderProperty),
        };
        sectionsPanel = new StackPanel { Classes = { "universal-nav-list-sections" } };
        var body = new StackPanel { Classes = { "universal-nav-list-body" }, Children = { titleText, sectionsPanel } };
        scrollViewer = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = body,
        };
        footerHost = new Border
        {
            Classes = { "universal-nav-list-footer" },
            Child = new ContentControl { [!ContentControl.ContentProperty] = new TemplateBinding(FooterProperty) },
        };
        Grid.SetRow(footerHost, 1);
        return new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Classes = { "universal-nav-list" },
            Children = { scrollViewer, footerHost },
        };
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        SyncSections();
        SyncEmbeddedState();
        UpdateChrome();
        ApplySelectionToSections(SelectedItem);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (attachedSections.Count == 0)
            SyncSections();
        SyncEmbeddedState();
        ApplySelectionToSections(SelectedItem);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachSections();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedItemProperty && !syncingSelection)
            ApplySelectionToSections(change.NewValue);
        else if (change.Property == ScaffoldParts.EmbeddedNavigationProperty)
            SyncEmbeddedState();
        else if (
            change.Property == HeaderProperty
            || change.Property == FooterProperty
            || change.Property == IsScrollableProperty
        )
            UpdateChrome();
    }

    private void SectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SyncSections();
        ApplySelectionToSections(SelectedItem);
    }

    private void SyncSections()
    {
        if (sectionsPanel is null)
            return;
        DetachSections();
        sectionsPanel.Children.Clear();
        foreach (var section in Sections)
        {
            section.OnItemSelected = OnSectionItemSelected;
            section.PropertyChanged += OnSectionPropertyChanged;
            attachedSections.Add(section);
            sectionsPanel.Children.Add(section);
        }
    }

    private void DetachSections()
    {
        foreach (var section in attachedSections)
        {
            section.OnItemSelected = null;
            section.PropertyChanged -= OnSectionPropertyChanged;
        }
        attachedSections.Clear();
    }

    private void OnSectionPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == NavigationSection.ItemsSourceProperty && !syncingSelection)
            ApplySelectionToSections(SelectedItem);
    }

    private void OnSectionItemSelected(NavigationSection active, object item)
    {
        if (syncingSelection)
            return;
        syncingSelection = true;
        try
        {
            foreach (var section in attachedSections.Where(section => !ReferenceEquals(section, active)))
                section.ClearSelection();
            SetCurrentValue(SelectedItemProperty, item);
        }
        finally
        {
            syncingSelection = false;
        }
    }

    private void ApplySelectionToSections(object? selected)
    {
        if (attachedSections.Count == 0)
            return;
        syncingSelection = true;
        try
        {
            var matched = false;
            foreach (var section in attachedSections)
            {
                if (!matched && section.SelectItem(selected))
                    matched = true;
                else
                    section.ClearSelection();
            }
        }
        finally
        {
            syncingSelection = false;
        }
    }

    private void SyncEmbeddedState()
    {
        var value = GetValue(ScaffoldParts.EmbeddedNavigationProperty);
        if (embedded == value)
            return;
        embedded = value;
        Classes.Set("embedded", value);
        UpdateChrome();
    }

    private void UpdateChrome()
    {
        if (titleText is not null)
            titleText.IsVisible = !embedded && !string.IsNullOrEmpty(Header);
        if (scrollViewer is not null)
            scrollViewer.VerticalScrollBarVisibility =
                !embedded && IsScrollable ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        if (footerHost is not null)
            footerHost.IsVisible = Footer is not null;
    }
}
