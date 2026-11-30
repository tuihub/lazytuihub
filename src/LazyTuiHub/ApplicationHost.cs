using System.Diagnostics.CodeAnalysis;
using System.Net;
using Google.Protobuf.Reflection;
using Google.Rpc;
using LazyTuiHub.Access;
using LazyTuiHub.Api;
using LazyTuiHub.Execution;
using LazyTuiHub.Plugins;
using LazyTuiHub.Ui;

namespace LazyTuiHub;

public static class ApplicationHost
{
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned host owns the runtime; failed startup disposes it here."
    )]
    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder
            .Services.AddGrpc()
            .AddJsonTranscoding(options => options.TypeRegistry = TypeRegistry.FromMessages(ErrorInfo.Descriptor));
        var plugins = HostComposition.Configure(builder.Services, builder.Configuration);
        WebApplication? app = null;
        try
        {
            var worker = builder.Configuration.GetValue<bool>("worker");
            if (worker)
                builder.Services.AddSingleton<IWorkerApi, WorkerApplication>();
            if (builder.Configuration.GetValue<bool>("demo"))
                builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            else if (
                !worker
                && !builder.Configuration.GetValue<bool>("Access:Enabled")
                && builder.Configuration["command"] is null
            )
                builder.Services.AddHostedService<PluginTaskService>();
            app = builder.Build();
            app.Services.GetRequiredService<PluginRuntime>().Activate(app.Services, worker ? null : app);
            if (worker)
                WorkerEndpoint.Map(app);
            else if (builder.Configuration.GetValue<bool>("Access:Enabled"))
                AccessHosting.Map(app);
            return app;
        }
        catch
        {
            if (app is not null)
                ((IDisposable)app).Dispose();
            else
                plugins.Dispose();
            throw;
        }
    }

    public static IHost CreateDesktop(string[] args) => CreateDesktop(Host.CreateApplicationBuilder(args));

    public static IHost CreateDesktop(HostApplicationBuilder builder) => CreateInteractive(builder, true);

    public static IHost CreateCli(string[] args) => CreateInteractive(Host.CreateApplicationBuilder(args), false);

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned host owns the runtime; failed startup disposes it here."
    )]
    private static IHost CreateInteractive(HostApplicationBuilder builder, bool desktop)
    {
        var remote = builder.Configuration["endpoint"];
        var frontend = desktop ? FrontendKind.Gui : FrontendKind.Cli;
        var plugins = remote is null
            ? HostComposition.Configure(builder.Services, builder.Configuration, frontend)
            : null;
        LazyTuiHub.Client.RemoteWorkspace? connection = null;
        IHost? host = null;
        try
        {
            if (remote is not null)
            {
                connection = new(
                    remote,
                    builder.Configuration["Access:Session"],
                    builder.Configuration["Access:Account"]
                );
                RemoteDesktop.Configure(builder, connection, frontend);
            }
            if (desktop)
                ConfigureDesktop(builder, remote is null);
            host = builder.Build();
            if (connection is not null)
                _ = host.Services.GetRequiredService<LazyTuiHub.Client.RemoteWorkspace>();
            plugins?.Activate(host.Services);
            return host;
        }
        catch
        {
            if (host is not null)
                host.Dispose();
            else
            {
                plugins?.Dispose();
                connection?.Dispose();
            }
            throw;
        }
    }

    private static void ConfigureDesktop(HostApplicationBuilder builder, bool local)
    {
        builder.Services.AddSingleton<DesktopSession>();
        builder.Services.AddSingleton(provider => new DesktopWindows(
            builder.Configuration["endpoint"]
                ?? Path.GetFileName(builder.Configuration["database"])
                ?? "Local workspace",
            surface => new WorkspaceRouter(() => Desktop.DesktopNavigation.Utility(provider, surface))
        ));
        builder.Services.AddSingleton(provider => new WorkspaceRouter(() =>
            Desktop.DesktopNavigation.Destinations(provider)
        ));
        if (
            local
            && !builder.Configuration.GetValue<bool>("demo")
            && !builder.Configuration.GetValue<bool>("Access:Enabled")
        )
            builder.Services.AddHostedService<PluginTaskService>();
    }
}
