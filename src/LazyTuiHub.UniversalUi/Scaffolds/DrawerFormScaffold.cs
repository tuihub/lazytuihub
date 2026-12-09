using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>A scrolling form with a fixed header and action footer.</summary>
/// <remarks>Busy forms disable fields and normal actions; ExtraFooterContent remains available for cancellation.</remarks>
public sealed partial class DrawerFormScaffold : TemplatedControl
{
    private readonly StackPanel fieldsHost = new() { Classes = { "universal-drawer-fields" } };
    internal static readonly DirectProperty<DrawerFormScaffold, StackPanel> FieldPanelProperty =
        AvaloniaProperty.RegisterDirect<DrawerFormScaffold, StackPanel>("FieldPanel", control => control.fieldsHost);
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<DrawerFormScaffold, string>(
        nameof(Title),
        ""
    );
    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        string?
    >(nameof(Description), null);
    public static readonly StyledProperty<string?> ErrorMessageProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        string?
    >(nameof(ErrorMessage), null);
    public static readonly StyledProperty<string?> PrimaryButtonTextProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        string?
    >(nameof(PrimaryButtonText), null);
    public static readonly StyledProperty<ICommand?> PrimaryCommandProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        ICommand?
    >(nameof(PrimaryCommand), null);
    public static readonly StyledProperty<object?> PrimaryCommandParameterProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        object?
    >(nameof(PrimaryCommandParameter), null);
    public static readonly StyledProperty<ActionRole> PrimaryRoleProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        ActionRole
    >(nameof(PrimaryRole), ActionRole.Normal);
    public static readonly StyledProperty<string> CloseButtonTextProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        string
    >(nameof(CloseButtonText), "Cancel");
    public static readonly StyledProperty<ICommand?> CloseCommandProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        ICommand?
    >(nameof(CloseCommand), null);
    public static readonly StyledProperty<object?> CloseCommandParameterProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        object?
    >(nameof(CloseCommandParameter), null);
    public static readonly StyledProperty<Control?> ExtraFooterContentProperty = AvaloniaProperty.Register<
        DrawerFormScaffold,
        Control?
    >(nameof(ExtraFooterContent), null);
    public static readonly StyledProperty<bool> IsBusyProperty = AvaloniaProperty.Register<DrawerFormScaffold, bool>(
        nameof(IsBusy),
        false
    );
    public static readonly DirectProperty<DrawerFormScaffold, Controls> FieldsProperty =
        AvaloniaProperty.RegisterDirect<DrawerFormScaffold, Controls>(nameof(Fields), control => control.Fields);

    static DrawerFormScaffold() =>
        TemplateProperty.OverrideDefaultValue<DrawerFormScaffold>(
            new FuncControlTemplate<DrawerFormScaffold>((owner, _) => owner.BuildTemplate())
        );

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
    public string? ErrorMessage
    {
        get => GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }
    public string? PrimaryButtonText
    {
        get => GetValue(PrimaryButtonTextProperty);
        set => SetValue(PrimaryButtonTextProperty, value);
    }
    public ICommand? PrimaryCommand
    {
        get => GetValue(PrimaryCommandProperty);
        set => SetValue(PrimaryCommandProperty, value);
    }
    public object? PrimaryCommandParameter
    {
        get => GetValue(PrimaryCommandParameterProperty);
        set => SetValue(PrimaryCommandParameterProperty, value);
    }
    public ActionRole PrimaryRole
    {
        get => GetValue(PrimaryRoleProperty);
        set => SetValue(PrimaryRoleProperty, value);
    }
    public string CloseButtonText
    {
        get => GetValue(CloseButtonTextProperty);
        set => SetValue(CloseButtonTextProperty, value);
    }
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }
    public object? CloseCommandParameter
    {
        get => GetValue(CloseCommandParameterProperty);
        set => SetValue(CloseCommandParameterProperty, value);
    }
    public Control? ExtraFooterContent
    {
        get => GetValue(ExtraFooterContentProperty);
        set => SetValue(ExtraFooterContentProperty, value);
    }
    public bool IsBusy
    {
        get => GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    [Content]
    public Controls Fields => fieldsHost.Children;
}
