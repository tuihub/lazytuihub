using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>A Button with design-specific visual emphasis. Content, templates, commands and keyboard behavior remain Button behavior.</summary>
/// <remarks>Use a control as Content for an icon, or an ordinary panel for icon and text. Give an icon-only button an accessible name.</remarks>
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

    /// <summary>The default content template places this icon beside Content. A caller's ContentTemplate owns its own composition.</summary>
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
        ResourcesChanged += DesignChanged;
        UpdateAppearance();
    }

    protected override Type StyleKeyOverride => typeof(Button);

    public ActionRole Role
    {
        get => GetValue(RoleProperty);
        set => SetValue(RoleProperty, value);
    }

    /// <summary>Visual emphasis; this does not set IsDefault, initial focus or a keyboard shortcut.</summary>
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
        if (change.Property == RoleProperty || change.Property == EmphasisProperty || change.Property == IconProperty)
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

    private void DesignChanged(object? sender, ResourcesChangedEventArgs e) => UpdateAppearance();

    private void UpdateAppearance()
    {
        PseudoClasses.Set(":destructive", Role == ActionRole.Destructive);
        PseudoClasses.Set(":prominent", Emphasis == ActionEmphasis.Prominent);
        PseudoClasses.Set(":quiet", Emphasis == ActionEmphasis.Quiet);
        PseudoClasses.Set(":has-icon", Icon.HasValue);
        var material = UniversalStyles.TryGetDesign(this, out var design) && design == UniversalDesign.Material;
        Classes.Set("accent", !material && Emphasis == ActionEmphasis.Prominent);
        Classes.Set("Filled", material && Emphasis == ActionEmphasis.Prominent);
        Classes.Set("Outlined", material && Emphasis == ActionEmphasis.Standard);
        Classes.Set("Text", material && Emphasis == ActionEmphasis.Quiet);
        Classes.Set("Destructive", material && Role == ActionRole.Destructive);
    }
}
