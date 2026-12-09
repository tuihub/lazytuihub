using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>A Button with design-specific visual emphasis. Content, templates, commands and keyboard behavior remain Button behavior.</summary>
public sealed class ActionButton : Button
{
    public static readonly StyledProperty<ActionRole> RoleProperty = AvaloniaProperty.Register<
        ActionButton,
        ActionRole
    >(nameof(Role));
    public static readonly StyledProperty<ActionEmphasis> EmphasisProperty = AvaloniaProperty.Register<
        ActionButton,
        ActionEmphasis
    >(nameof(Emphasis));
    public static readonly StyledProperty<UniversalSymbol?> IconProperty = AvaloniaProperty.Register<
        ActionButton,
        UniversalSymbol?
    >(nameof(Icon));
    public static readonly StyledProperty<Confirmation?> ConfirmationProperty = AvaloniaProperty.Register<
        ActionButton,
        Confirmation?
    >(nameof(Confirmation));
    private bool confirming;
    private IDisposable? iconOnlyContent;

    public UniversalSymbol? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Confirmation? Confirmation
    {
        get => GetValue(ConfirmationProperty);
        set => SetValue(ConfirmationProperty, value);
    }

    public ActionButton()
    {
        Classes.Add("universal-action");
        ResourcesChanged += (_, _) => UpdateAppearance();
        UpdateAppearance();
    }

    protected override Type StyleKeyOverride => typeof(Button);

    public ActionRole Role
    {
        get => GetValue(RoleProperty);
        set => SetValue(RoleProperty, value);
    }

    public ActionEmphasis Emphasis
    {
        get => GetValue(EmphasisProperty);
        set => SetValue(EmphasisProperty, value);
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        UpdateAppearance();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == RoleProperty
            || change.Property == EmphasisProperty
            || change.Property == IconProperty
            || change.Property == ContentProperty
        )
            UpdateAppearance();
        if (change.Property == ConfirmationProperty)
        {
            if (change.OldValue is Confirmation previous)
                LogicalChildren.Remove(previous);
            if (change.NewValue is Confirmation current)
                LogicalChildren.Add(current);
        }
    }

    protected override async void OnClick()
    {
        if (Confirmation is not { } request)
        {
            base.OnClick();
            return;
        }
        if (confirming || global::LazyTuiHub.UniversalUi.Confirmation.FindOwner(this) is not { } owner)
            return;
        var command = Command;
        var parameter = CommandParameter;
        if (command is not null && !command.CanExecute(parameter))
            return;
        confirming = true;
        try
        {
            if (await request.ShowAsync(owner) && (command is null || command.CanExecute(parameter)))
            {
                RaiseEvent(new RoutedEventArgs(ClickEvent));
                command?.Execute(parameter);
            }
        }
        finally
        {
            confirming = false;
        }
    }

    private void UpdateAppearance()
    {
        var hasContent = Content is not null && (Content is not string text || !string.IsNullOrEmpty(text));
        if (Icon.HasValue && !hasContent)
            iconOnlyContent ??= SetValue(ContentProperty, string.Empty, BindingPriority.Style);
        else if (iconOnlyContent is not null)
        {
            iconOnlyContent.Dispose();
            iconOnlyContent = null;
        }
        var destructive = Role == ActionRole.Destructive;
        var prominent = Emphasis == ActionEmphasis.Prominent;
        PseudoClasses.Set(":destructive", destructive);
        PseudoClasses.Set(":prominent", prominent);
        PseudoClasses.Set(":standard", Emphasis == ActionEmphasis.Standard);
        PseudoClasses.Set(":quiet", Emphasis == ActionEmphasis.Quiet);
        PseudoClasses.Set(":has-icon", Icon.HasValue);
        PseudoClasses.Set(":has-content", hasContent);
        var material = UniversalStyles.TryGetDesign(this, out var design) && design == UniversalDesign.Material;
        Classes.Set("accent", !material && prominent && !destructive);
        Classes.Set("Filled", material && prominent && !destructive);
        Classes.Set("Outlined", material && Emphasis == ActionEmphasis.Standard);
        Classes.Set("Destructive", material && destructive);
    }
}
