using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

/// <summary>A persistent, nonmodal status message. Closing changes IsOpen without invoking the action.</summary>
public sealed class StatusBanner : TemplatedControl
{
    public static readonly StyledProperty<StatusSeverity> SeverityProperty = AvaloniaProperty.Register<
        StatusBanner,
        StatusSeverity
    >(nameof(Severity));

    public StatusSeverity Severity
    {
        get => GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<StatusBanner, string?>(
        nameof(Title)
    );

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public static readonly StyledProperty<string?> MessageProperty = AvaloniaProperty.Register<StatusBanner, string?>(
        nameof(Message)
    );

    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public static readonly StyledProperty<string?> ActionTextProperty = AvaloniaProperty.Register<
        StatusBanner,
        string?
    >(nameof(ActionText));

    public string? ActionText
    {
        get => GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }

    public static readonly StyledProperty<ICommand?> ActionCommandProperty = AvaloniaProperty.Register<
        StatusBanner,
        ICommand?
    >(nameof(ActionCommand));

    public ICommand? ActionCommand
    {
        get => GetValue(ActionCommandProperty);
        set => SetValue(ActionCommandProperty, value);
    }

    public static readonly StyledProperty<object?> ActionCommandParameterProperty = AvaloniaProperty.Register<
        StatusBanner,
        object?
    >(nameof(ActionCommandParameter));

    public object? ActionCommandParameter
    {
        get => GetValue(ActionCommandParameterProperty);
        set => SetValue(ActionCommandParameterProperty, value);
    }

    public static readonly StyledProperty<bool> IsClosableProperty = AvaloniaProperty.Register<StatusBanner, bool>(
        nameof(IsClosable)
    );

    public bool IsClosable
    {
        get => GetValue(IsClosableProperty);
        set => SetValue(IsClosableProperty, value);
    }

    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<StatusBanner, bool>(
        nameof(IsOpen),
        true,
        defaultBindingMode: BindingMode.TwoWay
    );

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public static readonly StyledProperty<string> CloseButtonTextProperty = AvaloniaProperty.Register<
        StatusBanner,
        string
    >(nameof(CloseButtonText), "Dismiss message");

    public string CloseButtonText
    {
        get => GetValue(CloseButtonTextProperty);
        set => SetValue(CloseButtonTextProperty, value);
    }

    public static readonly DirectProperty<StatusBanner, UniversalSymbol> IconProperty = AvaloniaProperty.RegisterDirect<
        StatusBanner,
        UniversalSymbol
    >(nameof(Icon), control => control.Icon);

    public UniversalSymbol Icon =>
        Severity switch
        {
            StatusSeverity.Success => UniversalSymbol.Check,
            StatusSeverity.Warning => UniversalSymbol.Warning,
            StatusSeverity.Danger => UniversalSymbol.Error,
            _ => UniversalSymbol.Info,
        };

    public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent = RoutedEvent.Register<
        StatusBanner,
        RoutedEventArgs
    >(nameof(Closed), RoutingStrategies.Bubble);

    public event EventHandler<RoutedEventArgs>? Closed
    {
        add => AddHandler(ClosedEvent, value);
        remove => RemoveHandler(ClosedEvent, value);
    }
    private FAInfoBar? native;
    private Button? nativeClose;

    public StatusBanner()
    {
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
        UpdateSeverity();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (native is not null)
        {
            native.PropertyChanged -= NativeChanged;
            native.TemplateApplied -= NativeTemplateApplied;
        }
        nativeClose = null;
        base.OnApplyTemplate(e);
        native = e.NameScope.Find<FAInfoBar>("PART_NativeBanner");
        if (native is not null)
        {
            native.PropertyChanged += NativeChanged;
            native.TemplateApplied += NativeTemplateApplied;
            native.SetCurrentValue(FAInfoBar.IsOpenProperty, IsOpen);
            native.ApplyTemplate();
        }
        if (e.NameScope.Find<Button>("PART_Close") is { } close)
            close.Click += (_, _) => SetCurrentValue(IsOpenProperty, false);
        UpdateSeverity();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SeverityProperty)
        {
            RaisePropertyChanged(IconProperty, default, Icon);
            UpdateSeverity();
        }
        if (change.Property == IsOpenProperty)
        {
            native?.SetCurrentValue(FAInfoBar.IsOpenProperty, IsOpen);
            if (!IsOpen)
                RaiseEvent(new RoutedEventArgs(ClosedEvent));
        }
        if (change.Property == CloseButtonTextProperty)
            UpdateCloseText();
    }

    private void UpdateSeverity()
    {
        PseudoClasses.Set(":info", Severity == StatusSeverity.Info);
        PseudoClasses.Set(":success", Severity == StatusSeverity.Success);
        PseudoClasses.Set(":warning", Severity == StatusSeverity.Warning);
        PseudoClasses.Set(":danger", Severity == StatusSeverity.Danger);
        if (native is not null)
            native.Severity = Severity switch
            {
                StatusSeverity.Success => FAInfoBarSeverity.Success,
                StatusSeverity.Warning => FAInfoBarSeverity.Warning,
                StatusSeverity.Danger => FAInfoBarSeverity.Error,
                _ => FAInfoBarSeverity.Informational,
            };
    }

    private void NativeChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == FAInfoBar.IsOpenProperty && native is not null)
            SetCurrentValue(IsOpenProperty, native.IsOpen);
    }

    private void NativeTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        nativeClose = e.NameScope.Find<Button>("CloseButton");
        UpdateCloseText();
    }

    private void UpdateCloseText()
    {
        if (nativeClose is null)
            return;
        AutomationProperties.SetName(nativeClose, CloseButtonText);
        ToolTip.SetTip(nativeClose, CloseButtonText);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new StatusPeer(this);

    private sealed class StatusPeer(StatusBanner owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.StatusBar;

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrEmpty(name)
                ? string.Join(". ", new[] { owner.Title, owner.Message }.Where(text => !string.IsNullOrEmpty(text)))
                : name;
        }
    }
}
