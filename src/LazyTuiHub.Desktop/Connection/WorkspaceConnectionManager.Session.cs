using Avalonia.Threading;
using LazyTuiHub.Client;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class WorkspaceConnectionManager
{
    private void SessionChanged(object? sender, EventArgs args)
    {
        if (sender is not ClientSession session || ReferenceEquals(session, interactiveSignIn))
            return;
        var changedToken = session.Token;
        OnUi(() =>
        {
            if (!ReferenceEquals(sender, Current?.Session))
                return;
            if (!string.Equals(session.Token, changedToken, StringComparison.Ordinal))
                return;
            if (session.Token is not null && State != WorkspaceConnectionState.Connected)
                return;
            if (session.Token is not null)
            {
                ReplaceExternalSession(Current);
                return;
            }
            SessionExpired = session.Token is null && State == WorkspaceConnectionState.Connected;
            requiresFreshSession |= State == WorkspaceConnectionState.Connected;
            SetIdentity(null);
            State = WorkspaceConnectionState.AuthenticationRequired;
        });
    }

    private void ReplaceExternalSession(ConnectedWorkspace workspace)
    {
        SetIdentity(null);
        State = WorkspaceConnectionState.Opening;
        _ = transitions.RunAsync(async token =>
        {
            await Task.Yield();
            if (!ReferenceEquals(Current, workspace))
                return;
            if (workspace.Session?.Token is not { } bearer)
            {
                SessionExpired = true;
                requiresFreshSession = true;
                State = WorkspaceConnectionState.AuthenticationRequired;
                return;
            }
            try
            {
                await OpenAsync(
                    workspace.Target,
                    workspace.IsRemote,
                    false,
                    token,
                    ConnectionArguments.WithSession(currentArgs, bearer)
                );
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Application shutdown cancels this window-owned transition.
            }
            catch (Exception error)
            {
                ErrorMessage = error.GetBaseException().Message;
            }
        });
    }

    private void RemoteChanged(object? sender, RemoteConnectionChangedEventArgs args) =>
        OnUi(() =>
        {
            if (!ReferenceEquals(sender, Current?.Remote))
                return;
            if (args.Status == RemoteConnectionStatus.AuthenticationRequired && Current?.Session?.Token is not null)
                return;
            IsInterrupted = args.Status == RemoteConnectionStatus.Interrupted;
            if (args.Status == RemoteConnectionStatus.AuthenticationRequired)
            {
                requiresFreshSession = true;
                SessionExpired = true;
                SetIdentity(null);
                State = WorkspaceConnectionState.AuthenticationRequired;
            }
        });

    private static void OnUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
    }

    private void SetIdentity(WorkspaceIdentity? value)
    {
        expiration?.Cancel();
        expiration?.Dispose();
        expiration = null;
        Identity = value;
        if (value is null)
            return;
        expiration = new();
        _ = ExpireAsync(value.Expires, Current?.Session, Current?.Session?.Token, expiration.Token);
    }

    partial void OnIdentityChanged(WorkspaceIdentity? value)
    {
        OnPropertyChanged(nameof(Username));
        OnPropertyChanged(nameof(Account));
        OnPropertyChanged(nameof(Expires));
    }

    private static async Task ExpireAsync(
        DateTimeOffset expires,
        ClientSession? session,
        string? bearer,
        CancellationToken token
    )
    {
        try
        {
            while (expires - DateTimeOffset.UtcNow is { TotalMilliseconds: > 0 } remaining)
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(remaining.TotalMilliseconds, int.MaxValue)), token);
            if (!token.IsCancellationRequested && bearer is not null)
                session?.SignOut(bearer);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Replacing a workspace or session ends its expiry monitor.
        }
    }
}
