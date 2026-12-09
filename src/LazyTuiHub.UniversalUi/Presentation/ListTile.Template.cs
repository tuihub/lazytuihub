using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

public sealed partial class ListTile
{
    private static Border BuildTemplate(ListTile _, INameScope scope)
    {
        var leading = Slot(LeadingProperty, "PART_Leading", scope);
        leading.VerticalAlignment = VerticalAlignment.Center;
        var title = Slot(TitleProperty, "PART_Title", scope);
        title.Classes.Add("item-title");
        var description = Slot(DescriptionProperty, "PART_Description", scope);
        description.Classes.Add("caption");
        var trailing = Slot(TrailingProperty, "PART_Trailing", scope);
        trailing.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(trailing, Dock.Right);
        var badge = new Border
        {
            Classes = { "universal-list-badge" },
            VerticalAlignment = VerticalAlignment.Center,
            [!IsVisibleProperty] = new TemplateBinding(BadgeProperty)
            {
                Converter = new FuncValueConverter<string?, bool>(value => !string.IsNullOrEmpty(value)),
            },
            Child = new TextBlock
            {
                Classes = { "caption", "universal-list-badge-text" },
                [!TextBlock.TextProperty] = new TemplateBinding(BadgeProperty),
            },
        };
        DockPanel.SetDock(badge, Dock.Right);
        var text = new StackPanel
        {
            Name = "PART_Text",
            VerticalAlignment = VerticalAlignment.Center,
            Children = { title, description },
        };
        return new Border
        {
            [!Border.BackgroundProperty] = new TemplateBinding(BackgroundProperty),
            [!Border.BorderBrushProperty] = new TemplateBinding(BorderBrushProperty),
            [!Border.BorderThicknessProperty] = new TemplateBinding(BorderThicknessProperty),
            [!Border.CornerRadiusProperty] = new TemplateBinding(CornerRadiusProperty),
            [!Border.PaddingProperty] = new TemplateBinding(PaddingProperty),
            Child = new DockPanel { Name = "PART_Layout", Children = { leading, trailing, badge, text } },
        };
    }

    private static ContentPresenter Slot(StyledProperty<object?> property, string name, INameScope scope)
    {
        var presenter = new ContentPresenter
        {
            Name = name,
            TextWrapping = TextWrapping.Wrap,
            [!ContentPresenter.ContentProperty] = new TemplateBinding(property),
            [!IsVisibleProperty] = new TemplateBinding(property)
            {
                Converter = new FuncValueConverter<object?, bool>(value => value is not null),
            },
        };
        scope.Register(name, presenter);
        return presenter;
    }
}
