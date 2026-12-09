using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Layout;

namespace LazyTuiHub.UniversalUi;

public sealed partial class RemoteImage
{
    private static Border BuildTemplate(RemoteImage _, INameScope scope)
    {
        var picture = new Image
        {
            Name = "PART_Image",
            [!Image.StretchProperty] = new TemplateBinding(StretchProperty),
        };
        AutomationProperties.SetAccessibilityView(picture, AccessibilityView.Raw);
        var placeholder = new ContentPresenter
        {
            Name = "PART_Placeholder",
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        scope.Register("PART_Image", picture);
        scope.Register("PART_Placeholder", placeholder);
        return new Border
        {
            ClipToBounds = true,
            [!Border.BackgroundProperty] = new TemplateBinding(BackgroundProperty),
            [!Border.BorderBrushProperty] = new TemplateBinding(BorderBrushProperty),
            [!Border.BorderThicknessProperty] = new TemplateBinding(BorderThicknessProperty),
            [!Border.CornerRadiusProperty] = new TemplateBinding(CornerRadiusProperty),
            Child = new Grid { Children = { picture, placeholder } },
        };
    }
}
