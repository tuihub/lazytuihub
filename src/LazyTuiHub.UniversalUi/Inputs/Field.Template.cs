using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

public sealed partial class Field
{
    static Field()
    {
        HorizontalContentAlignmentProperty.OverrideDefaultValue<Field>(HorizontalAlignment.Stretch);
        TemplateProperty.OverrideDefaultValue<Field>(new FuncControlTemplate<Field>(BuildTemplate));
    }

    private static StackPanel BuildTemplate(Field _, INameScope scope)
    {
        var labelPart = new Label { Name = "PART_Label", Classes = { "field-label" } };
        var hintPart = new TextBlock
        {
            Name = "PART_Hint",
            TextWrapping = TextWrapping.Wrap,
            Classes = { "field-hint", "caption" },
        };
        var errorPart = new TextBlock
        {
            Name = "PART_Error",
            TextWrapping = TextWrapping.Wrap,
            Classes = { "field-error", "caption" },
        };
        AutomationProperties.SetLiveSetting(errorPart, AutomationLiveSetting.Polite);
        scope.Register("PART_Label", labelPart);
        scope.Register("PART_Hint", hintPart);
        scope.Register("PART_Error", errorPart);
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
        var accessory = new ContentPresenter
        {
            [!ContentPresenter.ContentProperty] = new TemplateBinding(HeaderAccessoryProperty),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var header = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(accessory, Dock.Right);
        header.Children.Add(accessory);
        header.Children.Add(labelPart);
        return new StackPanel { Name = "PART_Layout", Children = { header, content, hintPart, errorPart } };
    }
}
