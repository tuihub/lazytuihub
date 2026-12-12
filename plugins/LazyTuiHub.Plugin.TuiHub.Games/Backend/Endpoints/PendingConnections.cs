using System.Collections.Concurrent;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class PendingConnections : IDisposable
{
    private const int SignInTimeoutMinutes = 5;
    private const int RetentionMinutes = 10;
    private readonly ConcurrentDictionary<string, PendingSignIn> pending = new(StringComparer.Ordinal);

    public async Task<ConnectionAttempt> StartAsync(
        GameOperations operations,
        ResourceAccess access,
        string provider,
        string personalToken,
        CancellationToken requestToken
    )
    {
        PruneExpired();
        var entry = new PendingSignIn(access.Account, DateTimeOffset.UtcNow);
        var browser = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = entry.Start(operations, provider, personalToken, browser);
        _ = TrackCompletionAsync(entry, task);

        Task winner;
        try
        {
            winner = await Task.WhenAny(task, browser.Task).WaitAsync(requestToken);
        }
        catch (OperationCanceledException) when (requestToken.IsCancellationRequested)
        {
            entry.Cancel();
            throw;
        }

        if (winner == task)
            return new ConnectionAttempt("connected", await task, null, null);

        var authUrl = await browser.Task;
        var id = Guid.NewGuid().ToString("N");
        pending[id] = entry;
        return new ConnectionAttempt("pending", null, id, authUrl.AbsoluteUri);
    }

    public PendingStatus GetStatus(string id, string account)
    {
        PruneExpired();
        if (!pending.TryGetValue(id, out var entry) || !string.Equals(entry.Account, account, StringComparison.Ordinal))
            throw new KeyNotFoundException("Pending sign-in not found.");
        return entry.ReadStatus();
    }

    private static async Task TrackCompletionAsync(PendingSignIn entry, Task<GameOrigin> task)
    {
        try
        {
            var origin = await task;
            entry.Complete(origin);
        }
        catch (Exception error)
        {
            entry.Fail(error.GetBaseException().Message);
        }
        finally
        {
            entry.Dispose();
        }
    }

    private void PruneExpired()
    {
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-RetentionMinutes);
        foreach (var (id, entry) in pending)
        {
            if (entry.CreatedAt >= cutoff)
                continue;
            if (pending.TryRemove(new KeyValuePair<string, PendingSignIn>(id, entry)))
                entry.Cancel();
        }
    }

    public void Dispose()
    {
        foreach (var (_, entry) in pending)
            entry.Cancel();
        pending.Clear();
    }

    internal sealed record ConnectionAttempt(
        string Status,
        GameOrigin? Origin,
        string? PendingId,
        string? AuthorizationUrl
    );

    internal sealed record PendingStatus(string Status, GameOrigin? Origin, string? Error);

    private sealed class PendingSignIn(string account, DateTimeOffset createdAt) : IDisposable
    {
        private readonly Lock gate = new();
        private readonly CancellationTokenSource cts = new(TimeSpan.FromMinutes(SignInTimeoutMinutes));
        private PendingStatus status = new("pending", null, null);
        private bool disposed;

        public string Account { get; } = account;
        public DateTimeOffset CreatedAt { get; } = createdAt;

        public Task<GameOrigin> Start(
            GameOperations operations,
            string provider,
            string personalToken,
            TaskCompletionSource<Uri> browser
        )
        {
            var token = cts.Token;
            return Task.Run(
                () =>
                    operations.Bind(
                        provider,
                        new SecretInput(() => personalToken),
                        new InteractionOutput(_ => { }, uri => browser.TrySetResult(new Uri(uri))),
                        token
                    ),
                CancellationToken.None
            );
        }

        public PendingStatus ReadStatus()
        {
            lock (gate)
                return status;
        }

        public void Complete(GameOrigin origin)
        {
            lock (gate)
                status = new("connected", origin, null);
        }

        public void Fail(string error)
        {
            lock (gate)
                status = new("failed", null, error);
        }

        public void Cancel()
        {
            lock (gate)
            {
                if (disposed)
                    return;
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed.
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;
                disposed = true;
                cts.Dispose();
            }
        }
    }
}
