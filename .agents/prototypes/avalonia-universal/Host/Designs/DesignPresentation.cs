using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host.Designs;

internal abstract class DesignPresentation
{
    public abstract string Id { get; }
    public abstract IStyle CreateTheme();

    public virtual void StyleButton(Button button, ActionMeaning meaning) { }

    public virtual void ConfigureField(TextBox editor, Button? clear, FieldMeaning meaning) { }

    public virtual Control Page(IReadOnlyList<Control> children) =>
        new ScrollViewer { Content = Stack(children, 20), Margin = new Thickness(24) };

    public virtual Control Group(string title, IReadOnlyList<Control> children) =>
        Stack([new TextBlock { Text = title, FontSize = 18 }, .. children], 12);

    public virtual Control Actions(IReadOnlyList<RenderedAction> actions) =>
        new WrapPanel { Orientation = Orientation.Horizontal, Children = { } }.WithChildren(
            actions.Select(action => action.Button)
        );

    public virtual Control Tags(TextBox editor, Button add, ItemsControl tokens) =>
        Stack(
            [
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children = { editor, add.InColumn(1) },
                },
                tokens,
            ],
            8
        );

    public virtual Task<bool> ConfirmAsync(Window owner, ConfirmationRequest request) =>
        DialogWindow.ShowAsync(owner, request, actionFirst: false, defaultConfirm: false);

    protected static StackPanel Stack(IEnumerable<Control> children, double spacing) =>
        new StackPanel { Spacing = spacing }.WithChildren(children);
}
