using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.LogicalTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>A label, hint and caller-supplied error around a standard input control.</summary>
public sealed partial class Field : ContentControl
{
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<Field, string?>(
        nameof(Label)
    );
    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<Field, string?>(
        nameof(Description)
    );
    public static readonly StyledProperty<string?> ErrorTextProperty = AvaloniaProperty.Register<Field, string?>(
        nameof(ErrorText)
    );
    public static readonly StyledProperty<Control?> HeaderAccessoryProperty = AvaloniaProperty.Register<
        Field,
        Control?
    >(nameof(HeaderAccessory));
    public static readonly StyledProperty<Control?> LabelTargetProperty = AvaloniaProperty.Register<Field, Control?>(
        nameof(LabelTarget)
    );
    private static readonly StyledProperty<string?> AccessibleDescriptionProperty = AvaloniaProperty.Register<
        Field,
        string?
    >("AccessibleDescription");

    private Label? label;
    private TextBlock? hint;
    private TextBlock? error;
    private IDisposable? labelAssociation;
    private IDisposable? descriptionAssociation;

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>An error to display; validation remains with the input or view model.</summary>
    public string? ErrorText
    {
        get => GetValue(ErrorTextProperty);
        set => SetValue(ErrorTextProperty, value);
    }

    public Control? HeaderAccessory
    {
        get => GetValue(HeaderAccessoryProperty);
        set => SetValue(HeaderAccessoryProperty, value);
    }

    /// <summary>The actual input when Content contains a composite layout; otherwise Content is used.</summary>
    public Control? LabelTarget
    {
        get => GetValue(LabelTargetProperty);
        set => SetValue(LabelTargetProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        label = e.NameScope.Find<Label>("PART_Label");
        hint = e.NameScope.Find<TextBlock>("PART_Hint");
        error = e.NameScope.Find<TextBlock>("PART_Error");
        UpdateText();
        AssociateInput();
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        AssociateInput();
    }

    protected override void OnDetachedFromLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        ReleaseInput();
        base.OnDetachedFromLogicalTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == LabelProperty
            || change.Property == DescriptionProperty
            || change.Property == ErrorTextProperty
        )
            UpdateText();
        if (
            change.Property == ContentProperty
            || change.Property == LabelTargetProperty
            || change.Property == LabelProperty
        )
            AssociateInput();
    }

    private void UpdateText()
    {
        if (label is not null)
        {
            label.Content = Label;
            label.IsVisible = !string.IsNullOrEmpty(Label);
        }
        if (hint is not null)
        {
            hint.Text = Description;
            hint.IsVisible = !string.IsNullOrEmpty(Description);
        }
        if (error is not null)
        {
            error.Text = ErrorText;
            error.IsVisible = !string.IsNullOrEmpty(ErrorText);
        }
        PseudoClasses.Set(":error", !string.IsNullOrEmpty(ErrorText));
        SetValue(
            AccessibleDescriptionProperty,
            string.Join(
                Environment.NewLine,
                new[] { Description, ErrorText }.Where(value => !string.IsNullOrEmpty(value))
            )
        );
    }

    private void AssociateInput()
    {
        ReleaseInput();
        var target = LabelTarget ?? Content as Control;
        if (label is not null)
            label.Target = target;
        if (target is null)
            return;
        if (label is not null && !string.IsNullOrEmpty(Label))
            labelAssociation = target.SetValue(AutomationProperties.LabeledByProperty, label, BindingPriority.Style);
        descriptionAssociation = target.Bind(
            AutomationProperties.HelpTextProperty,
            this.GetObservable(AccessibleDescriptionProperty),
            BindingPriority.Style
        );
    }

    private void ReleaseInput()
    {
        labelAssociation?.Dispose();
        descriptionAssociation?.Dispose();
        labelAssociation = null;
        descriptionAssociation = null;
        if (label is not null)
            label.Target = null;
    }
}
