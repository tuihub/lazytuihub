using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaUniversal.Sdk;
using FluentAvalonia.Styling;
using FluentAvalonia.UI.Controls;

namespace AvaloniaUniversal.Host.Designs;

internal sealed class FluentDesign : DesignPresentation
{
    public override string Id => "fluent";

    public override IStyle CreateTheme() => new FluentAvaloniaTheme { PreferSystemTheme = false };

    public override void ConfigureField(TextBox editor, Button? clear, FieldMeaning meaning)
    {
        if (meaning != FieldMeaning.Search)
            return;
        editor.InnerLeftContent = new FASymbolIcon
        {
            Name = editor.Name + ".SearchIcon",
            Symbol = FASymbol.Find,
            FontSize = 16,
            Margin = new Thickness(8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        if (clear is null)
            return;
        clear.Bind(
            Button.IsVisibleProperty,
            new MultiBinding
            {
                Bindings =
                {
                    new Binding(nameof(TextBox.Text)) { Source = editor },
                    new Binding(nameof(InputElement.IsKeyboardFocusWithin)) { Source = editor },
                    new Binding(nameof(TextBox.IsReadOnly)) { Source = editor },
                    new Binding(nameof(TextBox.AcceptsReturn)) { Source = editor },
                    new Binding(nameof(TextBox.TextWrapping)) { Source = editor },
                },
                Converter = new FuncMultiValueConverter<object?, bool>(values =>
                    values.ToArray() is [string { Length: > 0 }, true, false, false, TextWrapping.NoWrap]
                ),
            }
        );
        clear.Click += (_, _) => editor.Focus();
    }

    public override Control Page(IReadOnlyList<Control> children) =>
        new ScrollViewer { Content = Stack(children, 24), Margin = new Thickness(24) };

    public override Control Group(string title, IReadOnlyList<Control> children) =>
        Stack(
            [
                new TextBlock
                {
                    Text = title,
                    FontSize = 20,
                    FontWeight = FontWeight.SemiBold,
                },
                .. children,
            ],
            12
        );

    public override Control Actions(IReadOnlyList<RenderedAction> actions)
    {
        var bar = new FACommandBar { DefaultLabelPosition = FACommandBarDefaultLabelPosition.Right };
        var hasOrdinaryAction = false;
        foreach (var action in actions)
        {
            if (action.Specification.Meaning == ActionMeaning.DeletePermanently && hasOrdinaryAction)
            {
                bar.PrimaryCommands.Add(new FACommandBarSeparator());
                hasOrdinaryAction = false;
            }
            else if (action.Specification.Meaning != ActionMeaning.DeletePermanently)
                hasOrdinaryAction = true;
            var button = new FACommandBarButton
            {
                Name = action.Button.Name,
                Label = action.Specification.Label,
                Command = action.Button.Command,
            };
            if (action.Specification.Parameter is BindingBase binding)
                button.Bind(Button.CommandParameterProperty, binding);
            else
                button.CommandParameter = action.Specification.Parameter;
            AutomationProperties.SetName(button, action.Specification.Label);
            ToolTip.SetTip(button, action.Specification.Label);
            bar.PrimaryCommands.Add(button);
        }
        return bar;
    }

    public override Control Tags(TextBox editor, Button add, ItemsControl tokens)
    {
        tokens.ItemsPanel = new FuncTemplate<Panel?>(() =>
            new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                ItemSpacing = 8,
                LineSpacing = 8,
            }
        );
        var entry = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        entry.Children.Add(editor);
        entry.Children.Add(add.InColumn(1));
        return Stack([entry, tokens], 8);
    }

    public override async Task<bool> ConfirmAsync(Window owner, ConfirmationRequest request)
    {
        var dialog = new FAContentDialog
        {
            Name = "DeletionConfirmation",
            Title = request.Title,
            Content = new TextBlock { Text = request.Message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = request.ConfirmText,
            CloseButtonText = request.CancelText,
            DefaultButton = FAContentDialogButton.Close,
        };
        dialog.Opened += (_, _) =>
        {
            var buttons = dialog.GetVisualDescendants().OfType<Button>().ToArray();
            AutomationProperties.SetAutomationId(
                buttons.Single(button => string.Equals(button.Name, "PrimaryButton", StringComparison.Ordinal)),
                "ConfirmDeletion"
            );
            AutomationProperties.SetAutomationId(
                buttons.Single(button => string.Equals(button.Name, "CloseButton", StringComparison.Ordinal)),
                "CancelDeletion"
            );
        };
        using var cancelAlias = HostInteraction.RegisterCancel(dialog, dialog.Hide);
        return await dialog.ShowAsync(owner) == FAContentDialogResult.Primary;
    }
}
