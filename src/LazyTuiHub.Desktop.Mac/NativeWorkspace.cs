using System.Runtime.InteropServices;
using System.Text.Json;
using CoreFoundation;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk.Ui.Mac;
using LazyTuiHub.Ui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Desktop.Mac;

internal sealed partial class NativeWorkspace(IServiceProvider services)
{
    private const string Framework = "@executable_path/../Frameworks/WorkspaceUI.framework/WorkspaceUI";
    private readonly WorkspaceRouter router = services.GetRequiredService<WorkspaceRouter>();
    private readonly DesktopSession lifetime = services.GetRequiredService<DesktopSession>();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Receive(nint payload);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint Mount(nint page, nint slot, nint item);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Shutdown();

    [LibraryImport(Framework, EntryPoint = "workspace_run")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial void RunNative(nint receive, nint mount, nint shutdown);

    [LibraryImport(Framework, EntryPoint = "workspace_update", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial void Update(string? state);

    public void RunWindow(Action stopHost)
    {
        var workspace = new WorkspaceSession(router, lifetime, action => DispatchQueue.MainQueue.DispatchAsync(action));
        var identity = services.GetService<ClientSession>();
        var closed = false;
        void Changed(object? sender, EventArgs args) =>
            DispatchQueue.MainQueue.DispatchAsync(() =>
            {
                if (!closed)
                    workspace.Navigate();
            });
        using var stop = services
            .GetRequiredService<IHostApplicationLifetime>()
            .ApplicationStopping.Register(() =>
                DispatchQueue.MainQueue.DispatchAsync(() =>
                {
                    if (!closed)
                        Update(null);
                })
            );
        void Close()
        {
            if (closed)
                return;
            closed = true;
            if (identity is not null)
                identity.Changed -= Changed;
            workspace.Close();
            try
            {
                lifetime.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                stopHost();
            }
        }
        workspace.Changed += (_, _) =>
            Update(JsonSerializer.Serialize(workspace.State, WorkspaceJson.Default.WorkspaceState));
        if (identity is not null)
            identity.Changed += Changed;
        Receive receive = payload =>
        {
            try
            {
                var intent = JsonSerializer.Deserialize(
                    Marshal.PtrToStringUTF8(payload)!,
                    WorkspaceJson.Default.WorkspaceIntent
                )!;
                Handle(workspace, intent);
            }
            catch (Exception error)
            {
                workspace.ReportError(error.GetBaseException().Message);
            }
        };
        Mount mount = MountView;
        Shutdown shutdown = () =>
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
        };
        try
        {
            RunNative(
                Marshal.GetFunctionPointerForDelegate(receive),
                Marshal.GetFunctionPointerForDelegate(mount),
                Marshal.GetFunctionPointerForDelegate(shutdown)
            );
        }
        finally
        {
            GC.KeepAlive(receive);
            GC.KeepAlive(mount);
            GC.KeepAlive(shutdown);
            Close();
        }
    }

    private static void Handle(WorkspaceSession workspace, WorkspaceIntent intent)
    {
        switch (intent.Kind)
        {
            case "start":
                workspace.Navigate();
                break;
            case "open":
                workspace.Open(intent.Key);
                break;
            case "load":
                workspace.Load(intent.Append);
                break;
            case "search":
                workspace.Search(intent.Value);
                break;
            case "filter":
                workspace.Filter(intent.Key, intent.Value);
                break;
            case "select":
                workspace.Select(intent.Selected);
                break;
            case "batch":
                workspace.Batch(intent.Key);
                break;
            case "perform":
                workspace.Perform(intent.Key, intent.Value);
                break;
            case "submit":
                workspace.Submit(intent.Fields);
                break;
            case "dismiss":
                workspace.Dismiss();
                break;
            default:
                throw new ArgumentException("Unknown workspace intent.", nameof(intent));
        }
    }

    private nint MountView(nint page, nint slot, nint item)
    {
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
}
