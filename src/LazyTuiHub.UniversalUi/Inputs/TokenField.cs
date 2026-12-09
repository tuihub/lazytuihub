using System.Collections.Specialized;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

/// <summary>Editable string tokens. Commands receive the token; without commands, the supplied list is edited directly.</summary>
public sealed class TokenField : TemplatedControl
{
    public static readonly StyledProperty<IList<string>?> ItemsSourceProperty = AvaloniaProperty.Register<
        TokenField,
        IList<string>?
    >(nameof(ItemsSource));
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<TokenField, string?>(
        nameof(Text),
        defaultBindingMode: BindingMode.TwoWay
    );
    public static readonly StyledProperty<string?> PlaceholderTextProperty = AvaloniaProperty.Register<
        TokenField,
        string?
    >(nameof(PlaceholderText));
    public static readonly StyledProperty<ICommand?> AddTokenCommandProperty = AvaloniaProperty.Register<
        TokenField,
        ICommand?
    >(nameof(AddTokenCommand));
    public static readonly StyledProperty<ICommand?> RemoveTokenCommandProperty = AvaloniaProperty.Register<
        TokenField,
        ICommand?
    >(nameof(RemoveTokenCommand));
    public static readonly StyledProperty<string> RemoveButtonTextProperty = AvaloniaProperty.Register<
        TokenField,
        string
    >(nameof(RemoveButtonText), "Remove");
    private readonly ItemsControl tokens = new();
    private readonly TextBox editor = new();
    private INotifyCollectionChanged? observedTokens;

    static TokenField() =>
        TemplateProperty.OverrideDefaultValue<TokenField>(
            new FuncControlTemplate<TokenField>((control, _) => control.CreateContent())
        );

    public TokenField()
    {
        Focusable = true;
        IsTabStop = false;
        tokens.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { Classes = { "universal-token-list" } });
        tokens.ItemTemplate = new FuncDataTemplate<string>((value, _) => CreateToken(value));
        editor.Name = "PART_TokenEditor";
        editor.Bind(TextBox.TextProperty, new Binding(nameof(Text)) { Source = this, Mode = BindingMode.TwoWay });
        editor.Bind(TextBox.PlaceholderTextProperty, new Binding(nameof(PlaceholderText)) { Source = this });
        editor.AddHandler(KeyDownEvent, EditorKeyDown, RoutingStrategies.Tunnel);
        editor.AddHandler(TextInputEvent, EditorTextInput, RoutingStrategies.Tunnel);
        AutomationProperties.SetName(editor, "New token");
    }

    public IList<string>? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }
    public ICommand? AddTokenCommand
    {
        get => GetValue(AddTokenCommandProperty);
        set => SetValue(AddTokenCommandProperty, value);
    }
    public ICommand? RemoveTokenCommand
    {
        get => GetValue(RemoveTokenCommandProperty);
        set => SetValue(RemoveTokenCommandProperty, value);
    }
    public string RemoveButtonText
    {
        get => GetValue(RemoveButtonTextProperty);
        set => SetValue(RemoveButtonTextProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsSourceProperty)
        {
            ObserveTokens();
            RefreshTokens();
        }
        if (change.Property == RemoveButtonTextProperty || change.Property == RemoveTokenCommandProperty)
            RefreshTokens();
        if (
            change.Property == AutomationProperties.NameProperty
            || change.Property == AutomationProperties.LabeledByProperty
            || change.Property == AutomationProperties.HelpTextProperty
        )
            UpdateAccessibleName();
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        ObserveTokens();
    }

    protected override void OnDetachedFromLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        if (observedTokens is not null)
            observedTokens.CollectionChanged -= TokensChanged;
        observedTokens = null;
        base.OnDetachedFromLogicalTree(e);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.Source == this)
            editor.Focus();
    }

    private void ObserveTokens()
    {
        if (observedTokens is not null)
            observedTokens.CollectionChanged -= TokensChanged;
        observedTokens = ((ILogical)this).IsAttachedToLogicalTree ? ItemsSource as INotifyCollectionChanged : null;
        if (observedTokens is not null)
            observedTokens.CollectionChanged += TokensChanged;
    }

    private StackPanel CreateContent()
    {
        if (tokens.Parent is Panel previous)
            previous.Children.Clear();
        return new StackPanel { Classes = { "universal-token-field" }, Children = { tokens, editor } };
    }

    private Button CreateToken(string value)
    {
        var remove = new Button
        {
            Command = RemoveTokenCommand,
            CommandParameter = value,
            IsEnabled = RemoveTokenCommand is not null || ItemsSource is { IsReadOnly: false },
            Classes = { "universal-token" },
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Classes = { "universal-token-content" },
                Children =
                {
                    new TextBlock { Text = value },
                    new SymbolIcon { Symbol = UniversalSymbol.Clear, Size = SymbolIconSize.Inline },
                },
            },
        };
        AutomationProperties.SetName(remove, $"{RemoveButtonText} {value}");
        remove.Click += (_, _) =>
        {
            if (remove.Command is null)
                RemoveToken(value);
            else
                Dispatcher.UIThread.Post(() =>
                {
                    RefreshTokens();
                    editor.Focus();
                });
        };
        remove.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Back or Key.Delete)
            {
                RemoveToken(value);
                e.Handled = true;
            }
        };
        return remove;
    }

    private void EditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Back && TextInputComposition.IsComposing(editor))
            return;
        if (e.Key == Key.Enter)
            e.Handled = AddToken();
        else if (e.Key == Key.Back && string.IsNullOrEmpty(Text) && ItemsSource is { Count: > 0 } values)
        {
            RemoveToken(values[^1]);
            e.Handled = true;
        }
    }

    private void EditorTextInput(object? sender, TextInputEventArgs e)
    {
        if (string.Equals(e.Text, ",", StringComparison.Ordinal))
            e.Handled = AddToken();
    }

    private bool AddToken()
    {
        var value = Text?.Trim();
        if (string.IsNullOrEmpty(value))
            return false;
        if (AddTokenCommand is { } command)
        {
            if (!command.CanExecute(value))
                return false;
            command.Execute(value);
        }
        else if (ItemsSource is { IsReadOnly: false } values)
            values.Add(value);
        else
            return false;
        SetCurrentValue(TextProperty, string.Empty);
        RefreshTokens();
        return true;
    }

    private void RemoveToken(string value)
    {
        if (RemoveTokenCommand is { } command)
        {
            if (!command.CanExecute(value))
                return;
            command.Execute(value);
        }
        else if (ItemsSource is { IsReadOnly: false } values)
            values.Remove(value);
        else
            return;
        RefreshTokens();
        editor.Focus();
    }

    private void TokensChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshTokens();

    private void RefreshTokens() => tokens.ItemsSource = ItemsSource?.ToArray();

    private void UpdateAccessibleName()
    {
        AutomationProperties.SetLabeledBy(editor, AutomationProperties.GetLabeledBy(this));
        AutomationProperties.SetName(editor, AutomationProperties.GetName(this) ?? "New token");
        AutomationProperties.SetHelpText(editor, AutomationProperties.GetHelpText(this));
    }
}
