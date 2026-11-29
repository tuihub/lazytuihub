using System.Runtime.InteropServices;
using System.Text.Json;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk.Ui.Mac;
using LazyTuiHub.Ui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Desktop.Mac;

internal sealed partial class NativeWorkspace(IServiceProvider services)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly WorkspaceRouter router = new(services);
    private readonly DesktopSession session = services.GetRequiredService<DesktopSession>();
    private readonly Dictionary<int, CancellationTokenSource> requests = [];
    private readonly Lock sync = new();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Receive(int id, nint message);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint Mount(nint page, nint slot, nint item);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Shutdown();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Run(Receive receive, Mount mount, Shutdown shutdown);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Reply(int id, [MarshalAs(UnmanagedType.LPUTF8Str)] string json);

    private static readonly nint Framework = NativeLibrary.Load(
        "@executable_path/../Frameworks/WorkspaceUI.framework/WorkspaceUI",
        typeof(NativeWorkspace).Assembly,
        DllImportSearchPath.SafeDirectories
    );

    private static T Export<T>(string symbol)
        where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(Framework, symbol));

    private readonly Reply reply = Export<Reply>("workspace_reply");

    public void RunWindow(Action stopHost)
    {
        var identity = services.GetService<ClientSession>();
        using var stop = services
            .GetRequiredService<IHostApplicationLifetime>()
            .ApplicationStopping.Register(() => reply(-1, "null"));
        void Changed(object? sender, EventArgs args)
        {
            router.Reset();
            reply(0, "null");
        }
        if (identity is not null)
            identity.Changed += Changed;
        var closed = false;
        void Close()
        {
            if (closed)
                return;
            closed = true;
            stop.Dispose();
            if (identity is not null)
                identity.Changed -= Changed;
            try
            {
                session.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                stopHost();
            }
        }
        void OnTerminate()
        {
            try
            {
                Close();
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"Desktop shutdown failed: {error}");
                Environment.ExitCode = 1;
            }
        }
        try
        {
            Export<Run>("workspace_run")(ReceiveRequest, MountView, OnTerminate);
        }
        finally
        {
            Close();
        }
    }

    private nint MountView(nint page, nint slot, nint item)
    {
        if (!OperatingSystem.IsMacOS())
            return 0;
        try
        {
            return router.Resolve(Marshal.PtrToStringUTF8(page)!) is IAppKitContent custom
                ? custom.CreateView(Marshal.PtrToStringUTF8(slot)!, Marshal.PtrToStringUTF8(item)!)
                : 0;
        }
        catch (Exception error)
        {
            LogMountFailure(services.GetRequiredService<ILogger<NativeWorkspace>>(), error);
            return 0;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not mount plugin AppKit content.")]
    private static partial void LogMountFailure(ILogger logger, Exception error);

    private void ReceiveRequest(int id, nint message)
    {
        if (message == 0)
        {
            lock (sync)
                requests.GetValueOrDefault(id)?.Cancel();
            return;
        }
        var payload = Marshal.PtrToStringUTF8(message)!;
        _ = session.RunAsync(async stopping =>
        {
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            lock (sync)
                requests.Add(id, cancel);
            try
            {
                var result = await Task.Run(
                        async () =>
                        {
                            var request = JsonSerializer.Deserialize<WorkspaceRequest>(payload, Json)!;
                            return await router.DispatchAsync(
                                request,
                                rows => reply(id, JsonSerializer.Serialize(new { update = rows }, Json)),
                                cancel.Token
                            );
                        },
                        cancel.Token
                    )
                    .ConfigureAwait(false);
                reply(id, JsonSerializer.Serialize(new { result }, Json));
            }
            catch (Exception error)
            {
                reply(id, JsonSerializer.Serialize(new { error = error.GetBaseException().Message }, Json));
            }
            finally
            {
                lock (sync)
                    requests.Remove(id);
            }
        });
    }
}
