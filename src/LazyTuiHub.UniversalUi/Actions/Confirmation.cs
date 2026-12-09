using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;
using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

/// <summary>A bindable two-choice confirmation. ShowAsync returns a decision; ActionButton can apply it to a captured command target.</summary>
public sealed class Confirmation : StyledElement
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<Confirmation, string>(
        nameof(Title),
        string.Empty
    );
    public static readonly StyledProperty<string?> MessageProperty = AvaloniaProperty.Register<Confirmation, string?>(
        nameof(Message)
    );
    public static readonly StyledProperty<object?> ContentProperty = AvaloniaProperty.Register<Confirmation, object?>(
        nameof(Content)
    );
    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty = AvaloniaProperty.Register<
        Confirmation,
        IDataTemplate?
    >(nameof(ContentTemplate));
    public static readonly StyledProperty<string> ConfirmTextProperty = AvaloniaProperty.Register<Confirmation, string>(
        nameof(ConfirmText),
        "Continue"
    );
    public static readonly StyledProperty<string> CancelTextProperty = AvaloniaProperty.Register<Confirmation, string>(
        nameof(CancelText),
        "Cancel"
    );
    public static readonly StyledProperty<ActionRole> RoleProperty = AvaloniaProperty.Register<
        Confirmation,
        ActionRole
    >(nameof(Role));
    public static readonly StyledProperty<ConfirmationButton> DefaultButtonProperty = AvaloniaProperty.Register<
        Confirmation,
        ConfirmationButton
    >(nameof(DefaultButton));
    public static readonly StyledProperty<ConfirmationButton> InitialButtonProperty = AvaloniaProperty.Register<
        Confirmation,
        ConfirmationButton
    >(nameof(InitialButton), ConfirmationButton.Cancel);
    public static readonly StyledProperty<Control?> InitialFocusProperty = AvaloniaProperty.Register<
        Confirmation,
        Control?
    >(nameof(InitialFocus));

    public Confirmation() { }

    public Confirmation(string title, object? content)
    {
        Title = title;
        Content = content;
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    [Content]
    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }
    public IDataTemplate? ContentTemplate
    {
        get => GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }
    public string ConfirmText
    {
        get => GetValue(ConfirmTextProperty);
        set => SetValue(ConfirmTextProperty, value);
    }
    public string CancelText
    {
        get => GetValue(CancelTextProperty);
        set => SetValue(CancelTextProperty, value);
    }
    public ActionRole Role
    {
        get => GetValue(RoleProperty);
        set => SetValue(RoleProperty, value);
    }
    public ConfirmationButton DefaultButton
    {
        get => GetValue(DefaultButtonProperty);
        set => SetValue(DefaultButtonProperty, value);
    }
    public ConfirmationButton InitialButton
    {
        get => GetValue(InitialButtonProperty);
        set => SetValue(InitialButtonProperty, value);
    }
    public Control? InitialFocus
    {
        get => GetValue(InitialFocusProperty);
        set => SetValue(InitialFocusProperty, value);
    }

    /// <summary>User cancellation or owner closure returns false. Token cancellation cancels the task. Custom Content takes precedence over Message.</summary>
    public Task<bool> ShowAsync(Window owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        if (!owner.IsVisible)
            return Task.FromResult(false);
        return UniversalStyles.GetDesign(owner) == UniversalDesign.Fluent
            ? FluentConfirmation.ShowAsync(owner, this, cancellationToken)
            : ConfirmationSession.ShowAsync(owner, this, cancellationToken);
    }

    internal Confirmation Capture() =>
        new()
        {
            Title = Title,
            Message = Message,
            Content = Content,
            ContentTemplate = ContentTemplate,
            ConfirmText = ConfirmText,
            CancelText = CancelText,
            Role = Role,
            DefaultButton = DefaultButton,
            InitialButton = InitialButton,
            InitialFocus = InitialFocus,
            DataContext = DataContext,
        };

    internal static Window? FindOwner(Control control)
    {
        var root = TopLevel.GetTopLevel(control);
        while (root is Avalonia.Controls.Primitives.PopupRoot popup)
            root = popup.ParentTopLevel;
        return root as Window;
    }
}
