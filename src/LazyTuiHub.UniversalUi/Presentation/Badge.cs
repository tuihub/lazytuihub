using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;

namespace LazyTuiHub.UniversalUi;

/// <summary>Compact count, status, or read-only category tag styled for the active design system.</summary>
public sealed class Badge : ContentControl
{
    public static readonly StyledProperty<BadgeTone> ToneProperty = AvaloniaProperty.Register<Badge, BadgeTone>(
        nameof(Tone),
        BadgeTone.Neutral
    );

    static Badge() => TemplateProperty.OverrideDefaultValue<Badge>(new FuncControlTemplate<Badge>(BuildTemplate));

    public Badge()
    {
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        UpdateTone();
    }

    public BadgeTone Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ToneProperty)
            UpdateTone();
    }

    private void UpdateTone()
    {
        PseudoClasses.Set(":neutral", Tone == BadgeTone.Neutral);
        PseudoClasses.Set(":elevated", Tone == BadgeTone.Elevated);
        PseudoClasses.Set(":accent", Tone == BadgeTone.Accent);
        PseudoClasses.Set(":success", Tone == BadgeTone.Success);
        PseudoClasses.Set(":warning", Tone == BadgeTone.Warning);
        PseudoClasses.Set(":danger", Tone == BadgeTone.Danger);
    }

    private static Border BuildTemplate(Badge _, INameScope scope)
    {
        var presenter = new ContentPresenter
        {
            Name = "PART_ContentPresenter",
            Classes = { "caption", "universal-badge-content" },
            [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentProperty),
            [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentTemplateProperty),
            [!ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(
                HorizontalContentAlignmentProperty
            ),
            [!ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(
                VerticalContentAlignmentProperty
            ),
        };
        scope.Register("PART_ContentPresenter", presenter);
        return new Border
        {
            [!Border.BackgroundProperty] = new TemplateBinding(BackgroundProperty),
            [!Border.BorderBrushProperty] = new TemplateBinding(BorderBrushProperty),
            [!Border.BorderThicknessProperty] = new TemplateBinding(BorderThicknessProperty),
            [!Border.CornerRadiusProperty] = new TemplateBinding(CornerRadiusProperty),
            [!Border.PaddingProperty] = new TemplateBinding(PaddingProperty),
            Child = presenter,
        };
    }
}
