using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host.Designs;

internal sealed class MaterialDesign : DesignPresentation
{
    public override string Id => "material";

    public override IStyle CreateTheme() => new CCSWE.Avalonia.Material.MaterialTheme();

    public override void StyleButton(Button button, ActionMeaning meaning)
    {
        button.Classes.Add(
            meaning switch
            {
                ActionMeaning.Invoke or ActionMeaning.AddItem => "Filled",
                ActionMeaning.RemoveItem => "Outlined",
                ActionMeaning.ClearInput => "Icon",
                _ => "Text",
            }
        );
        button.FontSize = 14;
        button.MinHeight = 48;
        if (meaning == ActionMeaning.RemoveItem)
        {
            button.Padding = new Thickness(12, 8);
            button.CornerRadius = new CornerRadius(8);
        }
        if (meaning == ActionMeaning.ClearInput)
        {
            button.MinWidth = 48;
            button.Content = Icon("Material_IconClose");
        }
    }

    public override void ConfigureField(TextBox editor, Button? clear, FieldMeaning meaning)
    {
        editor.Classes.Add("Filled");
        editor.FontSize = 16;
        editor.MinHeight = 56;
        editor.VerticalContentAlignment = VerticalAlignment.Center;
        if (clear is not null)
            clear.Bind(
                Visual.IsVisibleProperty,
                new Binding(nameof(TextBox.Text))
                {
                    Source = editor,
                    Converter = new FuncValueConverter<string?, bool>(text => !string.IsNullOrEmpty(text)),
                }
            );
        if (meaning == FieldMeaning.Search)
        {
            // Google Material Symbols, outlined Search; Apache-2.0. See MaterialSymbols.LICENSE.txt.
            // https://github.com/google/material-design-icons/blob/master/symbols/web/search/materialsymbolsoutlined/search_24px.svg
            var search = new PathIcon
            {
                Width = 24,
                Height = 24,
                VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse(
                    "M784-120 532-372q-30 24-69 38t-83 14q-109 0-184.5-75.5T120-580q0-109 75.5-184.5T380-840q109 0 184.5 75.5T640-580q0 44-14 83t-38 69l252 252-56 56ZM380-400q75 0 127.5-52.5T560-580q0-75-52.5-127.5T380-760q-75 0-127.5 52.5T200-580q0 75 52.5 127.5T380-400Z"
                ),
            };
            search.Margin = new Thickness(12, 0);
            editor.InnerLeftContent = search;
        }
    }

    public override Control Page(IReadOnlyList<Control> children) =>
        new ScrollViewer
        {
            Margin = new Thickness(24),
            FontSize = 14,
            Content = Stack(children, 24),
        };

    public override Control Group(string title, IReadOnlyList<Control> children)
    {
        var heading = new TextBlock { Text = title };
        heading.Classes.Add("TitleLarge");
        return Stack([heading, .. children], 16);
    }

    public override Control Actions(IReadOnlyList<RenderedAction> actions) =>
        new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            ItemSpacing = 8,
            LineSpacing = 8,
        }.WithChildren(actions.Select(action => action.Button));

    public override Control Tags(TextBox editor, Button add, ItemsControl tokens)
    {
        ConfigureField(editor, null, FieldMeaning.Text);
        tokens.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { ItemSpacing = 8, LineSpacing = 8 });
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Children = { editor, add.InColumn(1) },
        };
        return Stack([row, tokens], 8);
    }

    public override Task<bool> ConfirmAsync(Window owner, ConfirmationRequest request) =>
        MaterialDialog.ShowAsync(owner, request);

    private static PathIcon Icon(string resource)
    {
        var icon = new PathIcon
        {
            Width = 24,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center,
        };
        icon.Bind(PathIcon.DataProperty, new DynamicResourceExtension(resource));
        return icon;
    }
}
