using System.Diagnostics.CodeAnalysis;
using System.Net;
using Google.Protobuf.Reflection;
using Google.Rpc;
using LazyTuiHub.Access;
using LazyTuiHub.Api;
using LazyTuiHub.Execution;
using LazyTuiHub.Plugins;
using LazyTuiHub.Web;

namespace LazyTuiHub;

public static class ApplicationHost
{
    private const string AccessEnabled = "Access:Enabled";
    private const int DefaultHttpPort = 5170;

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
            var accessEnabled = builder.Configuration.GetValue<bool>(AccessEnabled);
            if (accessEnabled && !worker)
                plugins.Tasks.MarkDisabled("Account access mode requires explicit refresh.");
            ConfigureServerHost(builder, worker, accessEnabled);
            app = builder.Build();
            app.Services.GetRequiredService<PluginRuntime>().Activate(app.Services, worker ? null : app);
            MapServerEndpoints(app, worker, accessEnabled);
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

    private static void ConfigureServerHost(WebApplicationBuilder builder, bool worker, bool accessEnabled)
    {
        if (worker)
            builder.Services.AddSingleton<IWorkerApi, WorkerApplication>();
        else
        {
            if (accessEnabled)
            {
                builder.Services.AddSingleton<IWebSessionInspector, WebSessionInspector>();
                builder.Services.AddSingleton<LazyTuiHub.Web.Access.IAccountManagement, AccountManagementService>();
            }
            builder.Services.AddLazyTuiHubWeb();
            builder.Services.AddHostedService<RetentionCleanupService>();
        }
        if (worker || accessEnabled)
            return;
        builder.Services.AddHostedService<PluginTaskService>();
        if (!HasExplicitBinding(builder.Configuration))
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, DefaultHttpPort));
    }

    private static void MapServerEndpoints(WebApplication app, bool worker, bool accessEnabled)
    {
        var api = app.MapGroup("/api");
        if (worker)
        {
            WorkerEndpoint.Map(app, api);
            return;
        }
        if (accessEnabled)
            AccessHosting.Map(app, api);
        app.MapLazyTuiHubWeb(api);
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned host owns the runtime; failed startup disposes it here."
    )]
    public static IHost CreateCli(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        var plugins = HostComposition.Configure(builder.Services, builder.Configuration, attachCliSession: true);
        IHost? host = null;
        try
        {
            host = builder.Build();
            plugins.Activate(host.Services);
            return host;
        }
        catch
        {
            if (host is not null)
                host.Dispose();
            else
                plugins.Dispose();
            throw;
        }
    }

    private static bool HasExplicitBinding(ConfigurationManager configuration) =>
        !string.IsNullOrWhiteSpace(configuration["urls"])
        || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"))
        || configuration.GetSection("Kestrel:Endpoints").GetChildren().Any();
}
