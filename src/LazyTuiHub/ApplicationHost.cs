using System.Diagnostics.CodeAnalysis;
using System.Net;
using Google.Protobuf.Reflection;
using Google.Rpc;
using LazyTuiHub.Access;
using LazyTuiHub.Api;
using LazyTuiHub.Desktop;
using LazyTuiHub.Execution;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub;

public static class ApplicationHost
{
    private const string AccessEnabled = "Access:Enabled";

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
                && !builder.Configuration.GetValue<bool>(AccessEnabled)
                && builder.Configuration["command"] is null
            )
                builder.Services.AddHostedService<PluginTaskService>();
            app = builder.Build();
            app.Services.GetRequiredService<PluginRuntime>().Activate(app.Services, worker ? null : app);
            if (worker)
                WorkerEndpoint.Map(app);
            else if (builder.Configuration.GetValue<bool>(AccessEnabled))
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

    public static IHost CreateDesktop(
        string[] args,
        Action<IServiceCollection>? configure = null,
        Func<HttpMessageHandler>? remoteTransport = null
    ) => CreateInteractive(args, true, configure, remoteTransport);

    public static IHost CreateCli(string[] args) => CreateInteractive(args, false);

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned host owns the runtime; failed startup disposes it here."
    )]
    private static IHost CreateInteractive(
        string[] args,
        bool desktop,
        Action<IServiceCollection>? configure = null,
        Func<HttpMessageHandler>? remoteTransport = null
    )
    {
        var builder = Host.CreateApplicationBuilder(args);
        var remote = builder.Configuration["endpoint"];
        if (string.IsNullOrWhiteSpace(remote))
            remote = null;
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
                    builder.Configuration["Access:Account"],
                    remoteTransport?.Invoke()
                );
                builder.Services.AddSingleton(_ => connection);
                connection.Configure(
                    builder.Services,
                    HostComposition.PluginDirectory(builder.Configuration),
                    frontend,
                    Console.Error.WriteLine
                );
            }
            if (desktop)
                ConfigureDesktop(builder, remote is null);
            configure?.Invoke(builder.Services);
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
        if (local && builder.Configuration.GetValue<bool>(AccessEnabled))
            builder.Services.AddSingleton<IWorkspaceAuthentication, Operations.DesktopAuthentication>();
        builder.Services.AddSingleton<DesktopSession>();
        builder.Services.AddSingleton<RunDesktopOperation>(provider =>
            provider.GetRequiredService<DesktopSession>().RunAsync
        );
        if (
            local
            && !builder.Configuration.GetValue<bool>("demo")
            && !builder.Configuration.GetValue<bool>(AccessEnabled)
        )
            builder.Services.AddHostedService<PluginTaskService>();
    }
}
