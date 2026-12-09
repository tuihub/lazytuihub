using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

/// <summary>A visually grouped surface for ordinary Avalonia content.</summary>
public sealed class Card : HeaderedContentControl
{
    static Card()
    {
        HorizontalContentAlignmentProperty.OverrideDefaultValue<Card>(HorizontalAlignment.Stretch);
        TemplateProperty.OverrideDefaultValue<Card>(
            new FuncControlTemplate<Card>(
                (_, scope) =>
                {
                    var header = new ContentPresenter
                    {
                        Classes = { "section-title" },
                        TextWrapping = TextWrapping.Wrap,
                        [!ContentPresenter.ContentProperty] = new TemplateBinding(HeaderProperty),
                        [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(HeaderTemplateProperty),
                        [!IsVisibleProperty] = new TemplateBinding(HeaderProperty)
                        {
                            Converter = new FuncValueConverter<object?, bool>(value => value is not null),
                        },
                    };
                    var content = new ContentPresenter
                    {
                        Name = "PART_ContentPresenter",
                        [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentProperty),
                        [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentTemplateProperty),
                        [!ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(
                            HorizontalContentAlignmentProperty
                        ),
                        [!ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(
                            VerticalContentAlignmentProperty
                        ),
                    };
                    scope.Register("PART_ContentPresenter", content);
                    return new Border
                    {
                        [!Border.BackgroundProperty] = new TemplateBinding(BackgroundProperty),
                        [!Border.BorderBrushProperty] = new TemplateBinding(BorderBrushProperty),
                        [!Border.BorderThicknessProperty] = new TemplateBinding(BorderThicknessProperty),
                        [!Border.CornerRadiusProperty] = new TemplateBinding(CornerRadiusProperty),
                        [!Border.PaddingProperty] = new TemplateBinding(PaddingProperty),
                        Child = new StackPanel { Name = "PART_Layout", Children = { header, content } },
                    };
                }
            )
        );
    }
}
