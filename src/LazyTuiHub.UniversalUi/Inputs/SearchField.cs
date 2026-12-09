using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;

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

    protected override Type StyleKeyOverride => typeof(TextBox);

    public SearchField()
    {
        Classes.Add("universal-search");
        VerticalContentAlignment = VerticalAlignment.Center;
        var glyph = new PathIcon { Classes = { "universal-search-glyph" } };
        AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);
        scope = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Classes = { "universal-search-scope" } };
        AutomationProperties.SetAccessibilityView(scope, AccessibilityView.Raw);
        InnerLeftContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Classes = { "universal-search-adornment" },
            Children = { glyph, scope },
        };
        var dismiss = new PathIcon { Classes = { "universal-search-dismiss" } };
        AutomationProperties.SetAccessibilityView(dismiss, AccessibilityView.Raw);
        clear = new Button
        {
            Content = dismiss,
            Name = "PART_ClearButton",
            VerticalAlignment = VerticalAlignment.Center,
            Classes = { "universal-search-clear" },
        };
        clear.Click += ClearClick;
        InnerRightContent = clear;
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

    public bool IsComposing => TextInputComposition.IsComposing(this);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScopeNameProperty || change.Property == AutomationProperties.LabeledByProperty)
            UpdateScope();
        if (
            change.Property == TextProperty
            || change.Property == IsReadOnlyProperty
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
        clear.IsVisible = !IsReadOnly && !string.IsNullOrEmpty(Text);
        AutomationProperties.SetName(clear, ClearButtonText);
        ToolTip.SetTip(clear, ClearButtonText);
    }

    private void ClearClick(object? sender, RoutedEventArgs e)
    {
        SetCurrentValue(TextProperty, string.Empty);
        Focus();
    }
}
