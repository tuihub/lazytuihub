using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Sdk.Avalonia;

public abstract partial class DesktopViewModel(RunDesktopOperation run, ILogger? logger = null) : ObservableObject
{
    private int activeOperations;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? errorMessage;

    protected void ClearError() => ErrorMessage = null;

    protected Task ExecuteTrackedAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default
    ) =>
        run(async stopping =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, cancellationToken);
            activeOperations++;
            IsBusy = true;
            ErrorMessage = null;
            try
            {
                linked.Token.ThrowIfCancellationRequested();
                await operation(linked.Token);
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                ErrorMessage = error.GetBaseException().Message;
                if (logger is not null)
                    LogOperationFailure(logger, error);
            }
            finally
            {
                IsBusy = --activeOperations > 0;
            }
        });

    [LoggerMessage(Level = LogLevel.Error, Message = "Desktop operation failed.")]
    private static partial void LogOperationFailure(ILogger logger, Exception exception);
}
