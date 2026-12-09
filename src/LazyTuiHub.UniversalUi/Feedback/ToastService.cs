using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

/// <summary>Window-independent notifications. Bind a ToastHost to the same instance registered for view models.</summary>
public sealed class ToastService : IToastService, IDisposable
{
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(3);
    internal static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(150);
    private readonly ObservableCollection<ToastNotification> notifications = [];
    private readonly Dictionary<ToastNotification, IDisposable> timers = [];
    private bool disposed;
    private int generation;

    public ToastService() => Notifications = new ReadOnlyObservableCollection<ToastNotification>(notifications);

    public ReadOnlyObservableCollection<ToastNotification> Notifications { get; }

    public void Show(
        string message,
        ToastSeverity severity = ToastSeverity.Info,
        TimeSpan? duration = null,
        string? actionText = null,
        ICommand? actionCommand = null
    )
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed), this);
        var current = Volatile.Read(ref generation);
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Enqueue(message, severity, duration, actionText, actionCommand, current));
            return;
        }
        Enqueue(message, severity, duration, actionText, actionCommand, current);
    }

    private void Enqueue(
        string message,
        ToastSeverity severity,
        TimeSpan? duration,
        string? actionText,
        ICommand? actionCommand,
        int current
    )
    {
        if (current != Volatile.Read(ref generation))
            return;
        var notice = new ToastNotification(message, severity, actionText, actionCommand);
        var lifetime = duration ?? DefaultDuration;
        if (lifetime != Timeout.InfiniteTimeSpan)
            timers.Add(notice, DispatcherTimer.RunOnce(() => Dismiss(notice), lifetime));
        notifications.Add(notice);
    }

    public void Dismiss(ToastNotification notice)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (!notice.IsOpen || !notifications.Contains(notice))
            return;
        if (timers.Remove(notice, out var expiry))
            expiry.Dispose();
        notice.IsOpen = false;
        timers.Add(
            notice,
            DispatcherTimer.RunOnce(() => Remove(notice), UniversalMotion.Reduced ? TimeSpan.Zero : FadeDuration)
        );
    }

    private void Remove(ToastNotification notice)
    {
        if (timers.Remove(notice, out var timer))
            timer.Dispose();
        notifications.Remove(notice);
    }

    /// <summary>Removes current notifications and invalidates queued requests, for example when the workspace identity changes.</summary>
    public void Clear()
    {
        Dispatcher.UIThread.VerifyAccess();
        Interlocked.Increment(ref generation);
        RemoveAll();
    }

    private void RemoveAll()
    {
        foreach (var timer in timers.Values)
            timer.Dispose();
        timers.Clear();
        notifications.Clear();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Interlocked.Increment(ref generation);
        if (Dispatcher.UIThread.CheckAccess())
            RemoveAll();
        else
            Dispatcher.UIThread.Post(RemoveAll);
    }
}
