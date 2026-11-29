using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Channels;
using LazyTuiHub.Sdk.Ui;
using LazyTuiHub.Sdk.Ui.Mac;

namespace LazyTuiHub.Plugin.TuiHub.TransferFixture;

internal sealed class Transfers : IWorkspacePage, IObservableWorkspace, IBatchWorkspace, IAppKitContent
{
    private readonly Channel<IReadOnlyList<UiItem>> updates = Channel.CreateUnbounded<IReadOnlyList<UiItem>>();
    private UiItem[] rows =
    [
        new("a", "Alpha", Progress: 0.1),
        new("b", "Beta", Progress: 0.3),
        new("c", "Gamma", Progress: 0.5),
    ];

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token) =>
        Task.FromResult(
            new UiPageContent(
                Volatile.Read(ref rows),
                "No transfers.",
                SelectionActions: [new("pause", "Pause Selected")]
            )
        );

    public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
        Task.FromResult(new UiDetail("Transfer Details", item, CustomView: "priority"));

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    ) => throw new InvalidOperationException("No individual actions.");

    public IAsyncEnumerable<IReadOnlyList<UiItem>> ObserveAsync(UiQuery query, CancellationToken token) =>
        updates.Reader.ReadAllAsync(token);

    public async Task<UiBatchResult> ApplyAsync(string action, IReadOnlyList<string> items, CancellationToken token)
    {
        if (action is not "pause" || !items.ToHashSet(StringComparer.Ordinal).SetEquals(["a", "b"]))
            throw new InvalidOperationException("Expected Alpha and Beta.");
        UiItem[] reordered =
        [
            new("c", "Gamma", Progress: 0.6),
            new("b", "Beta", Progress: 0.5),
            new("a", "Alpha", Progress: 0.2),
        ];
        Volatile.Write(ref rows, reordered);
        await updates.Writer.WriteAsync(reordered, token);
        await Task.Delay(TimeSpan.FromSeconds(1), token);
        Volatile.Write(ref rows, [reordered[0], reordered[1]]);
        return new("Alpha paused. Beta needs another attempt.", ["b"]);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint MakeView();

    [SupportedOSPlatform("macos")]
    public nint CreateView(string slot, string item) =>
        slot is "priority"
            ? Marshal.GetDelegateForFunctionPointer<MakeView>(
                NativeLibrary.GetExport(NativeLibrary.GetMainProgramHandle(), "review_priority_view")
            )()
            : 0;
}
