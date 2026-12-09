using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using AvaloniaUniversal.Sdk;
using Devolutions.AvaloniaTheme.MacOS;
using Path = Avalonia.Controls.Shapes.Path;

namespace AvaloniaUniversal.Host.Designs;

internal sealed class MacDesign : DesignPresentation
{
    public override string Id => "macos";

    public override IStyle CreateTheme()
    {
        var theme = new DevolutionsMacOsTheme();
        theme.BeginInit();
        theme.EndInit();
        return theme;
    }

    public override void ConfigureField(TextBox editor, Button? clear, FieldMeaning meaning)
    {
        if (meaning != FieldMeaning.Search)
            return;
        var icon = new Path
        {
            Width = 14,
            Height = 14,
            Margin = new Thickness(6, 0, 4, 0),
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.5,
            StrokeLineCap = PenLineCap.Round,
            Data = Geometry.Parse("M 6.5,1 A 5.5,5.5 0 1 1 6.5,12 A 5.5,5.5 0 1 1 6.5,1 M 10.5,10.5 L 15,15"),
        };
        icon.Bind(Shape.StrokeProperty, new Binding(nameof(TextBox.Foreground)) { Source = editor });
        editor.InnerLeftContent = icon;
        clear?.Bind(
            Control.IsVisibleProperty,
            new Binding(nameof(TextBox.Text))
            {
                Source = editor,
                Converter = new FuncValueConverter<string?, bool>(text => !string.IsNullOrEmpty(text)),
            }
        );
    }

    public override Control Page(IReadOnlyList<Control> children) =>
        new ScrollViewer { Content = Stack(children, spacing: 24), Margin = new Thickness(24) };

    public override Control Group(string title, IReadOnlyList<Control> children)
    {
        var content = Stack(children, spacing: 10);
        return new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                },
                content,
            },
        };
    }

    public override Control Actions(IReadOnlyList<RenderedAction> actions)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        foreach (var action in actions)
            row.Children.Add(action.Button);
        return row;
    }

    public override Control Tags(TextBox editor, Button add, ItemsControl tokens)
    {
        var entry = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(add, 1);
        entry.Children.Add(editor);
        entry.Children.Add(add);
        return new StackPanel { Spacing = 8, Children = { entry, tokens } };
    }

    public override Task<bool> ConfirmAsync(Window owner, ConfirmationRequest request) =>
        MacAlertWindow.ShowAsync(owner, request);
}
