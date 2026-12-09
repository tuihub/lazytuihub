using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>A standard TextBox with a scope name and a clear action; Text retains its native binding behavior.</summary>
public sealed class SearchField : TextBox
{
    public static readonly StyledProperty<string?> ScopeNameProperty = AvaloniaProperty.Register<SearchField, string?>(
        nameof(ScopeName)
    );
    public static readonly StyledProperty<string> ClearButtonTextProperty = AvaloniaProperty.Register<
        SearchField,
        string
    >(nameof(ClearButtonText), "Clear search");

    private readonly TextBlock scope;
    private readonly Button clear;
    private IDisposable? accessibleName;
    private UniversalDesign design;

    protected override Type StyleKeyOverride => typeof(TextBox);

    public SearchField()
    {
        Classes.Add("universal-search");
        var glyph = new PathIcon { Classes = { "universal-search-glyph" } };
        AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);
        scope = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Classes = { "universal-search-scope" } };
        AutomationProperties.SetAccessibilityView(scope, AccessibilityView.Raw);
        InnerLeftContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Classes = { "universal-search-adornment" },
            Children = { glyph, scope },
        };
        var dismiss = new PathIcon { Classes = { "universal-search-dismiss" } };
        AutomationProperties.SetAccessibilityView(dismiss, AccessibilityView.Raw);
        clear = new Button
        {
            Content = dismiss,
            Name = "PART_ClearButton",
            Classes = { "universal-search-clear" },
        };
        clear.Click += ClearClick;
        InnerRightContent = clear;
        ResourcesChanged += DesignChanged;
        UpdateScope();
        UpdateClear();
    }

    public string? ScopeName
    {
        get => GetValue(ScopeNameProperty);
        set => SetValue(ScopeNameProperty, value);
    }

    public string ClearButtonText
    {
        get => GetValue(ClearButtonTextProperty);
        set => SetValue(ClearButtonTextProperty, value);
    }

    /// <summary>Queries the standard input-method client's uncommitted text while handling editor shortcuts.</summary>
    public bool IsComposing => TextInputComposition.IsComposing(this);

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        design = UniversalStyles.GetDesign(this);
        UpdateClear();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScopeNameProperty || change.Property == AutomationProperties.LabeledByProperty)
            UpdateScope();
        if (
            change.Property == TextProperty
            || change.Property == IsReadOnlyProperty
            || change.Property == AcceptsReturnProperty
            || change.Property == IsKeyboardFocusWithinProperty
            || change.Property == ClearButtonTextProperty
        )
            UpdateClear();
    }

    private void UpdateScope()
    {
        if (scope is null)
            return;
        scope.Text = ScopeName;
        scope.IsVisible = !string.IsNullOrEmpty(ScopeName);
        string? name = string.IsNullOrEmpty(ScopeName) ? "Search" : ScopeName;
        if (AutomationProperties.GetLabeledBy(this) is not null)
            name = null;
        accessibleName?.Dispose();
        accessibleName = SetValue(AutomationProperties.NameProperty, name, BindingPriority.Style);
    }

    private void UpdateClear()
    {
        if (clear is null)
            return;
        clear.IsVisible =
            !IsReadOnly
            && !string.IsNullOrEmpty(Text)
            && (design != UniversalDesign.Fluent || (!AcceptsReturn && IsKeyboardFocusWithin));
        AutomationProperties.SetName(clear, ClearButtonText);
        ToolTip.SetTip(clear, ClearButtonText);
    }

    private void DesignChanged(object? sender, ResourcesChangedEventArgs e)
    {
        if (UniversalStyles.TryGetDesign(this, out var selected))
        {
            design = selected;
            UpdateClear();
        }
    }

    private void ClearClick(object? sender, RoutedEventArgs e)
    {
        SetCurrentValue(TextProperty, string.Empty);
        Focus();
    }
}
