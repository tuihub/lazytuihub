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

    [Fact]
    public async Task MarkingAnItemRetainsItsDetailUntilTheReaderSelectsAnotherItem()
    {
        using var lifetime = new DesktopSession();
        var reader = new Reader();
        var callbacks = Channel.CreateUnbounded<Action>();
        var session = new WorkspaceSession(new(() => [new("reader", "Reader", null, () => reader)]), lifetime, action =>
            callbacks.Writer.TryWrite(action)
        );
        var token = TestContext.Current.CancellationToken;
        try
        {
            session.Navigate();
            await UntilAsync(() => session.State.Detail?.Title == "first");
            session.Perform("mark", "first");
            await UntilAsync(() =>
                !session.State.Submitting && !session.State.Loading && session.State.Content.Items.Count == 1
            );
            session.Load();
            await UntilAsync(() => !session.State.Loading);
            Assert.Equal(["first"], session.State.Selection);
            Assert.Equal("first", session.State.Detail?.Title);
            session.Select(["second"]);
            await UntilAsync(() => session.State.Detail?.Title == "second");
            Assert.Equal(["second"], session.State.Selection);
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

    private sealed class Reader : IWorkspacePage
    {
        private bool read;

        public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token) =>
            Task.FromResult(
                new UiPageContent(
                    read ? [new("second", "Second")] : [new("first", "First"), new("second", "Second")],
                    ""
                )
            );

        public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
            Task.FromResult(new UiDetail(item, "", [new("mark", "Mark as read", RetainDetail: true)]));

        public Task<string> InvokeAsync(
            string action,
            string item,
            IReadOnlyDictionary<string, string> fields,
            CancellationToken token
        )
        {
            read = true;
            return Task.FromResult("Marked as read.");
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
