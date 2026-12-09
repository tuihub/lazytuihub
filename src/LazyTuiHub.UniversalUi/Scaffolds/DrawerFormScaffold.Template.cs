using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

public sealed partial class DrawerFormScaffold
{
    private const int FooterRow = 2;
    private Button? closeButton;
    private ActionButton? cancelButton;
    private ActionButton? primaryButton;
    private TextBlock? descriptionText;
    private Border? errorPanel;
    private ProgressBar? busyProgress;

    private Grid BuildTemplate()
    {
        var heading = BuildHeader();
        var fields = BuildFields();
        Grid.SetRow(fields, 1);
        var footer = BuildFooter();
        Grid.SetRow(footer, FooterRow);
        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Classes = { "universal-drawer-form" },
            Children = { heading, fields, footer },
        };
    }

    private Border BuildHeader()
    {
        closeButton = ScaffoldParts.IconButton(CloseButtonText, UniversalSymbol.Close);
        Grid.SetColumn(closeButton, 1);
        var title = new TextBlock
        {
            Classes = { "section-title" },
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.TextProperty] = new TemplateBinding(TitleProperty),
        };
        return new Border
        {
            Classes = { "universal-drawer-header" },
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { title, closeButton } },
        };
    }

    private ScrollViewer BuildFields()
    {
        descriptionText = new TextBlock
        {
            Classes = { "caption", "universal-drawer-description" },
            TextWrapping = TextWrapping.Wrap,
            [!TextBlock.TextProperty] = new TemplateBinding(DescriptionProperty),
        };
        var fields = ScaffoldParts.Slot(FieldPanelProperty, "universal-drawer-field-panel");
        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel
            {
                Classes = { "universal-drawer-fields" },
                Children = { descriptionText, fields },
            },
            Classes = { "universal-drawer-body" },
        };
    }

    private Border BuildFooter()
    {
        errorPanel = new Border
        {
            Classes = { "universal-drawer-error" },
            Child = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                [!TextBlock.TextProperty] = new TemplateBinding(ErrorMessageProperty),
            },
        };
        AutomationProperties.SetLiveSetting(errorPanel, AutomationLiveSetting.Assertive);
        cancelButton = new ActionButton
        {
            [!ContentControl.ContentProperty] = new TemplateBinding(CloseButtonTextProperty),
        };
        primaryButton = new ActionButton
        {
            Emphasis = ActionEmphasis.Prominent,
            [!ContentControl.ContentProperty] = new TemplateBinding(PrimaryButtonTextProperty),
            [!ActionButton.RoleProperty] = new TemplateBinding(PrimaryRoleProperty),
            [!Button.CommandProperty] = new TemplateBinding(PrimaryCommandProperty),
            [!Button.CommandParameterProperty] = new TemplateBinding(PrimaryCommandParameterProperty),
        };
        var actions = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Classes = { "universal-drawer-actions" },
            Children = { cancelButton, primaryButton },
        };
        Grid.SetColumn(actions, 1);
        busyProgress = new ProgressBar
        {
            IsIndeterminate = true,
            Height = ScaffoldParts.ProgressHeight,
            MinHeight = 0,
        };
        var accessory = ScaffoldParts.Slot(ExtraFooterContentProperty, "universal-drawer-accessory");
        return new Border
        {
            Classes = { "universal-drawer-footer" },
            Child = new StackPanel
            {
                Classes = { "universal-drawer-fields" },
                Children =
                {
                    errorPanel,
                    busyProgress,
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { accessory, actions } },
                },
            },
        };
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        UpdateForm();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        UpdateForm();
    }

    private void UpdateForm()
    {
        if (closeButton is null || cancelButton is null || primaryButton is null)
            return;
        closeButton.Command = CloseCommand ?? GetValue(ScaffoldContext.DrawerCloseCommandProperty);
        closeButton.CommandParameter = CloseCommandParameter;
        closeButton.IsEnabled = !IsBusy;
        AutomationProperties.SetName(closeButton, CloseButtonText);
        ToolTip.SetTip(closeButton, CloseButtonText);
        cancelButton.Command = closeButton.Command;
        cancelButton.CommandParameter = CloseCommandParameter;
        descriptionText!.IsVisible = !string.IsNullOrEmpty(Description);
        errorPanel!.IsVisible = !string.IsNullOrEmpty(ErrorMessage);
        primaryButton.IsVisible = !string.IsNullOrEmpty(PrimaryButtonText);
        fieldsHost.IsEnabled = !IsBusy;
        cancelButton.IsEnabled = !IsBusy;
        primaryButton.IsEnabled = !IsBusy;
        busyProgress!.IsVisible = IsBusy;
    }
}
