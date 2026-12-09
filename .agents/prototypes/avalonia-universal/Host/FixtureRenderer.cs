using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaUniversal.Host.Designs;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host;

// This is the experiment's fixture assembly, not a product-wide control renderer.
internal sealed class FixtureRenderer(DesignPresentation design, bool semantic, Window owner)
{
    internal Control Create(UiPage page, object model)
    {
        var children = page.Content.Select(CreateNode).ToArray();
        var root = semantic
            ? design.Page(children)
            : new ScrollViewer
            {
                Margin = new Thickness(24),
                Content = new StackPanel { Spacing = 16 }.WithChildren(children),
            };
        root.Name = page.Id;
        root.DataContext = model;
        return root;
    }

    private Control CreateNode(UiNode node)
    {
        Control result = node switch
        {
            UiGroup group => Group(group),
            UiField field => Field(field),
            UiTags tags => Tags(tags),
            UiList list => List(list),
            UiToggle toggle => Toggle(toggle),
            UiText text => Text(text),
            UiActions actions => Actions(actions),
            UiContent content => content.Create(),
            _ => throw new NotSupportedException($"The comparison fixture does not handle {node.GetType().Name}."),
        };
        if (result.Name is null)
            result.Name = node.Id;
        return result;
    }

    private Control Group(UiGroup group)
    {
        var children = group.Content.Select(CreateNode).ToArray();
        return semantic
            ? design.Group(group.Title, children)
            : new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = group.Title, FontWeight = FontWeight.SemiBold },
                },
            }.WithChildren(children);
    }

    private StackPanel Field(UiField field)
    {
        var editor = new TextBox { Name = field.Id, PlaceholderText = field.Label };
        AutomationProperties.SetName(editor, field.Label);
        editor.Bind(TextBox.TextProperty, field.Value);
        Button? clear = null;
        if (field.Clear is { } clearCommand)
        {
            clear = new Button
            {
                Name = field.Id + ".Clear",
                Content = "×",
                Command = clearCommand,
            };
            AutomationProperties.SetName(
                clear,
                field.Meaning == FieldMeaning.Search ? "Clear search text" : "Clear " + field.Label
            );
            ToolTip.SetTip(clear, AutomationProperties.GetName(clear));
            clear.Click += (_, _) => Dispatcher.UIThread.Post(() => editor.Focus());
            editor.InnerRightContent = clear;
            if (semantic)
                design.StyleButton(clear, ActionMeaning.ClearInput);
        }
        if (field.Meaning == FieldMeaning.Search)
            editor.InnerLeftContent = new TextBlock
            {
                Text = "⌕",
                Margin = new Thickness(8, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
        if (field.Submit is { } submit)
            editor.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter && submit.CanExecute(null))
                {
                    submit.Execute(null);
                    e.Handled = true;
                }
            };
        if (semantic)
            design.ConfigureField(editor, clear, field.Meaning);
        return new StackPanel
        {
            Name = field.Id + ".Container",
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = field.Label },
                editor,
            },
        };
    }

    private StackPanel Tags(UiTags tags)
    {
        var editor = new TextBox { Name = tags.Id + ".Input", PlaceholderText = "Add a label" };
        AutomationProperties.SetName(editor, tags.Label);
        editor.Bind(TextBox.TextProperty, tags.Draft);
        var add = new Button
        {
            Name = tags.Id + ".Add",
            Content = "Add label",
            Command = tags.Add,
        };
        if (semantic)
            design.StyleButton(add, ActionMeaning.AddItem);
        add.Click += (_, _) => Dispatcher.UIThread.Post(() => editor.Focus());
        editor.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && tags.Add.CanExecute(null))
            {
                tags.Add.Execute(null);
                e.Handled = true;
            }
        };
        var items = new ItemsControl { Name = tags.Id + ".Items", ItemsSource = tags.Items };
        items.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { ItemSpacing = 6, LineSpacing = 6 });
        items.ItemTemplate = new FuncDataTemplate<object>(
            (tag, _) =>
            {
                var label = tag?.ToString() ?? "";
                var button = new Button
                {
                    Name = tags.Id + ".Remove." + label,
                    Content = new TextBlock { Text = label + " ×", TextWrapping = TextWrapping.Wrap },
                    Command = tags.Remove,
                    CommandParameter = tag,
                };
                AutomationProperties.SetName(button, "Remove " + label);
                if (semantic)
                    design.StyleButton(button, ActionMeaning.RemoveItem);
                button.Click += (_, _) => Dispatcher.UIThread.Post(() => editor.Focus());
                button.KeyDown += (_, e) =>
                {
                    if (e.Key is Key.Delete or Key.Back && tags.Remove.CanExecute(tag))
                    {
                        tags.Remove.Execute(tag);
                        e.Handled = true;
                        Dispatcher.UIThread.Post(() => editor.Focus());
                    }
                    else if (e.Key is Key.Left or Key.Right)
                    {
                        var buttons = items.GetVisualDescendants().OfType<Button>().ToArray();
                        var index = Array.IndexOf(buttons, button);
                        var next = index + (e.Key == Key.Right ? 1 : -1);
                        if (next >= 0 && next < buttons.Length)
                            buttons[next].Focus();
                        e.Handled = true;
                    }
                };
                return button;
            }
        );
        var content = semantic
            ? design.Tags(editor, add, items)
            : new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children = { editor, add },
                    },
                    items,
                },
            };
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = tags.Label },
                content,
            },
        };
    }

    private static ListBox List(UiList list)
    {
        var control = new ListBox
        {
            Name = list.Id,
            ItemsSource = list.Items,
            ItemTemplate = list.ItemTemplate,
            MinHeight = 120,
        };
        control.Bind(SelectingItemsControl.SelectedItemProperty, list.SelectedItem);
        AutomationProperties.SetName(control, list.Label);
        return control;
    }

    private static ToggleSwitch Toggle(UiToggle toggle)
    {
        var control = new ToggleSwitch { Name = toggle.Id, Content = toggle.Label };
        control.Bind(ToggleButton.IsCheckedProperty, toggle.Value);
        return control;
    }

    private static TextBlock Text(UiText text)
    {
        var control = new TextBlock { Name = text.Id, TextWrapping = TextWrapping.Wrap };
        control.Bind(TextBlock.TextProperty, text.Text);
        if (text.Meaning == TextMeaning.Status)
            AutomationProperties.SetLiveSetting(control, AutomationLiveSetting.Polite);
        return control;
    }

    private Control Actions(UiActions actions)
    {
        var buttons = actions.Items.Select(action => new RenderedAction(action, ActionButton(action))).ToArray();
        return semantic
            ? design.Actions(buttons)
            : new WrapPanel { ItemSpacing = 8, LineSpacing = 8 }.WithChildren(buttons.Select(item => item.Button));
    }

    private Button ActionButton(UiAction action)
    {
        ICommand command = action.Command;
        if (action.Confirmation is not null)
        {
            Func<Window, ConfirmationRequest, Task<bool>> confirm = (window, request) =>
                DialogWindow.ShowAsync(window, request);
            if (semantic)
                confirm = design.ConfirmAsync;
            command = new ConfirmingCommand(action, owner, confirm);
        }
        var button = new Button
        {
            Name = action.Id,
            Content = action.Label,
            Command = command,
        };
        if (action.Parameter is BindingBase binding)
            button.Bind(Button.CommandParameterProperty, binding);
        else
            button.CommandParameter = action.Parameter;
        AutomationProperties.SetName(button, action.Label);
        if (semantic)
            design.StyleButton(button, action.Meaning);
        return button;
    }
}
