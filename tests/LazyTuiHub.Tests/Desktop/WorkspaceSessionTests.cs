using System.Threading.Channels;
using LazyTuiHub.Sdk.Ui;
using LazyTuiHub.Ui;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class WorkspaceSessionTests
{
    [Fact]
    public async Task BatchCompletionPreservesNewerSelectionAfterReordering()
    {
        using var lifetime = new DesktopSession();
        var plugin = new Transfers();
        var router = new WorkspaceRouter(() => [new("transfers", "Transfers", null, () => plugin)]);
        var callbacks = Channel.CreateUnbounded<Action>();
        var session = new WorkspaceSession(router, lifetime, action => callbacks.Writer.TryWrite(action));
        var token = TestContext.Current.CancellationToken;
        try
        {
            session.Navigate();
            await UntilAsync(() => !session.State.Loading);
            session.Select(["a", "b"]);
            session.Batch("pause");
            Assert.Equal(["a", "b"], await plugin.Targets.Task.WaitAsync(token));
            session.Select(["c"]);
            plugin.Outcome.SetResult(new("Beta needs another attempt.", ["b"]));
            await UntilAsync(() => !session.State.Applying && !session.State.Loading);
            Assert.Equal(["c", "b"], session.State.Content.Items.Select(item => item.Id));
            Assert.Equal(["c"], session.State.Selection);
            Assert.Equal("Beta needs another attempt.", session.State.Notice);
        }
        finally
        {
            session.Close();
            await lifetime.StopAsync();
        }

        async Task UntilAsync(Func<bool> condition)
        {
            while (!condition())
                (await callbacks.Reader.ReadAsync(token))();
        }
    }

    private sealed class Transfers : IWorkspacePage, IBatchWorkspace
    {
        public TaskCompletionSource<IReadOnlyList<string>> Targets { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<UiBatchResult> Outcome { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
        {
            UiItem[] items = Outcome.Task.IsCompleted
                ? [new("c", "Gamma"), new("b", "Beta")]
                : [new("a", "Alpha"), new("b", "Beta"), new("c", "Gamma")];
            return Task.FromResult(new UiPageContent(items, "", SelectionActions: [new("pause", "Pause")]));
        }

        public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
            Task.FromResult(new UiDetail(item, ""));

        public Task<string> InvokeAsync(
            string action,
            string item,
            IReadOnlyDictionary<string, string> fields,
            CancellationToken token
        ) => throw new NotSupportedException();

        public Task<UiBatchResult> ApplyAsync(string action, IReadOnlyList<string> items, CancellationToken token)
        {
            Targets.SetResult(items);
            return Outcome.Task.WaitAsync(token);
        }
    }
}
