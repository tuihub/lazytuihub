using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;

namespace LazyTuiHub.UniversalUi;

/// <summary>Displays the notifications of a shared ToastService without taking focus.</summary>
public sealed class ToastHost : ItemsControl
{
    public static readonly StyledProperty<ToastService?> ServiceProperty = AvaloniaProperty.Register<
        ToastHost,
        ToastService?
    >(nameof(Service));
    private static readonly FuncValueConverter<bool, double> OpacityConverter = new(open => open ? 1 : 0);

    public ToastHost()
    {
        Classes.Add("universal-toast-host");
        ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Classes = { "universal-toast-stack" } });
        ItemTemplate = new FuncDataTemplate<ToastNotification>((notice, _) => CreateNotification(notice));
    }

    public ToastService? Service
    {
        get => GetValue(ServiceProperty);
        set => SetValue(ServiceProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ServiceProperty)
            SetCurrentValue(ItemsSourceProperty, Service?.Notifications);
    }

    private Border CreateNotification(ToastNotification notice)
    {
        var service = Service;
        var banner = new StatusBanner
        {
            Message = notice.Message,
            Severity = notice.Severity switch
            {
                ToastSeverity.Success => StatusSeverity.Success,
                ToastSeverity.Warning => StatusSeverity.Warning,
                ToastSeverity.Danger => StatusSeverity.Danger,
                _ => StatusSeverity.Info,
            },
            ActionText = notice.ActionText,
            ActionCommand = notice.ActionCommand,
            IsClosable = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var card = new Border { Classes = { "universal-toast-card" }, Child = banner };
        if (!UniversalMotion.Reduced)
            card.Transitions =
            [
                new DoubleTransition { Property = OpacityProperty, Duration = ToastService.FadeDuration },
            ];
        card.Bind(
            OpacityProperty,
            new Binding(nameof(ToastNotification.IsOpen)) { Source = notice, Converter = OpacityConverter }
        );
        banner.Closed += (_, _) => service?.Dismiss(notice);
        return card;
    }
}
