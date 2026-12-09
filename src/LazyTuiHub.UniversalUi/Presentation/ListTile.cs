using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;

namespace LazyTuiHub.UniversalUi;

/// <summary>Presentation slots for a list row; selection and invocation belong to its containing control.</summary>
public sealed partial class ListTile : TemplatedControl
{
    private ContentPresenter? titlePresenter;
    private ContentPresenter? descriptionPresenter;

    public static readonly StyledProperty<object?> LeadingProperty = AvaloniaProperty.Register<ListTile, object?>(
        nameof(Leading)
    );
    public static readonly StyledProperty<object?> TitleProperty = AvaloniaProperty.Register<ListTile, object?>(
        nameof(Title)
    );
    public static readonly StyledProperty<object?> DescriptionProperty = AvaloniaProperty.Register<ListTile, object?>(
        nameof(Description)
    );
    public static readonly StyledProperty<object?> TrailingProperty = AvaloniaProperty.Register<ListTile, object?>(
        nameof(Trailing)
    );
    public static readonly StyledProperty<string?> BadgeProperty = AvaloniaProperty.Register<ListTile, string?>(
        nameof(Badge)
    );

    static ListTile() =>
        TemplateProperty.OverrideDefaultValue<ListTile>(new FuncControlTemplate<ListTile>(BuildTemplate));

    public object? Leading
    {
        get => GetValue(LeadingProperty);
        set => SetValue(LeadingProperty, value);
    }

    public object? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public object? Trailing
    {
        get => GetValue(TrailingProperty);
        set => SetValue(TrailingProperty, value);
    }

    public string? Badge
    {
        get => GetValue(BadgeProperty);
        set => SetValue(BadgeProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        titlePresenter = e.NameScope.Find<ContentPresenter>("PART_Title");
        descriptionPresenter = e.NameScope.Find<ContentPresenter>("PART_Description");
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ListTileAutomationPeer(this);
}
