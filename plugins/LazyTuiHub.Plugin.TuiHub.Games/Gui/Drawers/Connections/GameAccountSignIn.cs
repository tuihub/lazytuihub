using LazyTuiHub.Interaction;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal static class GameAccountSignIn
{
    public static async Task<GameOrigin> ConnectAsync(
        GamesWorkspaceContext context,
        GameAccountProvider provider,
        string secret,
        Action awaitingBrowser,
        CancellationToken token
    )
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var browser = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = context.Operations.Bind(
            provider.Id,
            new SecretInput(() => secret),
            new InteractionOutput(_ => { }, address => browser.TrySetResult(new Uri(address))),
            stop.Token
        );
        if (await Task.WhenAny(connection, browser.Task) == browser.Task)
        {
            awaitingBrowser();
            try
            {
                await context.Platform.OpenExternalUriAsync(await browser.Task);
            }
            catch
            {
                await stop.CancelAsync();
                try
                {
                    await connection;
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                    // Drain the cancelled sign-in and preserve the browser-opening failure below.
                }
                throw;
            }
        }
        return await connection;
    }
}
