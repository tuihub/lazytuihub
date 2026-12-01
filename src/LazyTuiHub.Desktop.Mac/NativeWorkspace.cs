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
    private delegate nint Mount(nint surface, nint slot, nint item);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Shutdown();

    [LibraryImport(Framework, EntryPoint = "workspace_run")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial void RunNative(nint receive, nint mount, nint shutdown);

    [LibraryImport(Framework, EntryPoint = "workspace_update", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial void Update(string? state);

    private System.Diagnostics.ProcessStartInfo? relaunch;
    private readonly DesktopWindows windows = services.GetRequiredService<DesktopWindows>();
    private readonly Dictionary<string, WorkspaceSession> sessions = new Dictionary<string, WorkspaceSession>(
        StringComparer.Ordinal
    );

    private void Send(NativeScene scene) =>
        Update(
            JsonSerializer.Serialize(
                scene with
                {
                    AccountAction = identity switch
                    {
                        null => null,
                        { Token: null } or { Connection: "signin" } => "login",
                        _ => "logout",
                    },
                },
                WorkspaceJson.Default.NativeScene
            )
        );

    private WorkspaceSession Session(string surface, WorkspaceRouter? windowRouter = null)
    {
        if (sessions.TryGetValue(surface, out var existing))
            return existing;
        var session = new WorkspaceSession(
            windowRouter ?? (surface is "workspace" ? router : windows.Open(surface)),
            lifetime,
            action => DispatchQueue.MainQueue.DispatchAsync(action),
            uri => Send(new(surface, windows.Location, Browser: uri))
        );
        session.Changed += (_, _) => Send(new(surface, windows.Location, session.State));
        if (surface is "settings")
            session.ActionCompleted += (_, _) =>
            {
                if (sessions.TryGetValue("workspace", out var main) && main.State.Page is not null)
                    main.Load();
            };
        return sessions[surface] = session;
    }

    private readonly ClientSession? identity = services.GetService<ClientSession>();
    private string? account;
    private Task? shutdownTask;
    private bool closed;

    private void ConnectionChanged(object? sender, EventArgs args) =>
        DispatchQueue.MainQueue.DispatchAsync(() =>
        {
            if (!closed && identity is not null)
                foreach (var session in sessions.Values.ToArray())
                    session.ConnectionChanged(identity.Connection);
        });

    private void Changed(object? sender, EventArgs args) =>
        DispatchQueue.MainQueue.DispatchAsync(() =>
        {
            if (closed)
                return;
            var next = identity?.Account;
            var resume = next is not null && next.Equals(account, StringComparison.Ordinal);
            account = next;
            foreach (var session in sessions.Values.ToArray())
                session.Navigate(resume);
        });

    [LibraryImport(Framework, EntryPoint = "workspace_stopped")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial void DidStop();

    private Task CloseAsync(Func<Task> stopHost)
    {
        if (shutdownTask is not null)
            return shutdownTask;
        closed = true;
        if (identity is not null)
        {
            identity.Changed -= Changed;
            identity.ConnectionChanged -= ConnectionChanged;
        }
        foreach (var session in sessions.Values)
            session.Close();
        shutdownTask = Task.Run(async () =>
        {
            try
            {
                try
                {
                    await lifetime.StopAsync().ConfigureAwait(false);
                }
                finally
                {
                    await stopHost().ConfigureAwait(false);
                }
                if (relaunch is not null)
                    System.Diagnostics.Process.Start(relaunch)?.Dispose();
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"Desktop shutdown failed: {error}");
                Environment.ExitCode = 1;
            }
        });
        return shutdownTask;
    }

    private async Task ReplyWhenStoppedAsync(Func<Task> stopHost)
    {
        await CloseAsync(stopHost).ConfigureAwait(false);
        DidStop();
    }

    public void RunWindow(Func<Task> stopHost)
    {
        account = identity?.Account;
        using var stop = services
            .GetRequiredService<IHostApplicationLifetime>()
            .ApplicationStopping.Register(() =>
                DispatchQueue.MainQueue.DispatchAsync(() =>
                {
                    if (!closed)
                        Update(null);
                })
            );
        if (identity is not null)
        {
            identity.Changed += Changed;
            identity.ConnectionChanged += ConnectionChanged;
        }
        Receive receive = payload =>
        {
            try
            {
                var intent = JsonSerializer.Deserialize(
                    Marshal.PtrToStringUTF8(payload)!,
                    WorkspaceJson.Default.WorkspaceIntent
                )!;
                DispatchIntent(intent);
            }
            catch (Exception error)
            {
                Session("workspace").ReportError(error.GetBaseException().Message);
            }
        };
        Mount mount = MountView;
        Shutdown shutdown = () => _ = ReplyWhenStoppedAsync(stopHost);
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
            CloseAsync(stopHost).GetAwaiter().GetResult();
        }
    }

    private void DispatchIntent(WorkspaceIntent intent)
    {
        if (intent.Kind is "start-window")
        {
            var parent = Session(intent.Fields["parent"]);
            var windowRouter = parent.CreateWindowRouter(intent.Fields["page"], intent.Key, intent.Value);
            var child = Session(intent.Surface, windowRouter);
            child.Navigate();
            if (intent.Fields.TryGetValue("action", out var action))
                child.OpenAction(intent.Key, new Dictionary<string, string>(StringComparer.Ordinal), action);
            return;
        }
        if (intent.Kind is "close-window")
        {
            if (sessions.Remove(intent.Surface, out var child))
                child.Close();
            return;
        }
        if (intent.Kind is "relaunch" && intent.Surface is "settings")
        {
            try
            {
                relaunch = WorkspaceRelaunch.Prepare(intent.Key, intent.Value);
                Update(null);
            }
            catch (ArgumentException error)
            {
                Session(intent.Surface).ReportError(error.Message);
            }
            return;
        }
        Handle(Session(intent.Surface), intent);
    }

    private static void Handle(WorkspaceSession workspace, WorkspaceIntent intent)
    {
        switch (intent.Kind)
        {
            case "suspend":
                workspace.Close();
                break;
            case "start":
                workspace.Navigate();
                break;
            case "open-action":
                workspace.OpenAction(intent.Key, intent.Fields, intent.Value);
                break;
            case "navigate":
                workspace.Open(intent.Key, intent.Fields, clearSearch: true);
                break;
            case "open":
                workspace.Open(intent.Key, intent.Fields.Count > 0 ? intent.Fields : null);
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
            case "lookup":
                workspace.Lookup(intent.Fields);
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

    private nint MountView(nint surface, nint slot, nint item)
    {
        try
        {
            return sessions.GetValueOrDefault(Marshal.PtrToStringUTF8(surface)!)?.CurrentPage is IAppKitContent custom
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
