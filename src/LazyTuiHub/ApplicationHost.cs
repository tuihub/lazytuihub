using System.Diagnostics.CodeAnalysis;
using System.Net;
using Google.Protobuf.Reflection;
using Google.Rpc;
using LazyTuiHub.Access;
using LazyTuiHub.Api;
using LazyTuiHub.Configuration;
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
        var configuration = AppConfiguration.Load(args, typeof(ApplicationHost).Assembly);
        var builder = WebApplication.CreateEmptyBuilder(
            new WebApplicationOptions
            {
                ApplicationName = typeof(ApplicationHost).Assembly.GetName().Name,
                ContentRootPath = AppContext.BaseDirectory,
            }
        );
        builder.Configuration.AddConfiguration(configuration);
        builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
        builder.Logging.AddConsole();
        builder.WebHost.UseKestrel(
            (context, options) => options.Configure(context.Configuration.GetSection("Kestrel"))
        );
        if (configuration["urls"] is { Length: > 0 } urls)
            builder.WebHost.UseUrls(
                urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            );
        builder.Services.AddRouting();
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
            var runtime = app.Services.GetRequiredService<PluginRuntime>();
            runtime.Activate(app.Services, worker ? null : app);
            if (!worker)
                app.Services.GetRequiredService<AccountAuthority>().BindPluginProviders(runtime, app.Services);
            MapServerEndpoints(app, worker);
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
            builder.Services.AddSingleton<IWebSessionInspector, WebSessionInspector>();
            builder.Services.AddSingleton<LazyTuiHub.Web.Access.IAccountManagement, AccountManagementService>();
            builder.Services.AddLazyTuiHubWeb();
            builder.Services.AddHostedService<RetentionCleanupService>();
        }
        if (worker || accessEnabled)
            return;
        builder.Services.AddHostedService<PluginTaskService>();
        if (!HasExplicitBinding(builder.Configuration))
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, DefaultHttpPort));
    }

    private static void MapServerEndpoints(WebApplication app, bool worker)
    {
        var api = app.MapGroup("/api");
        if (worker)
        {
            WorkerEndpoint.Map(app, api);
            return;
        }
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
        var configuration = AppConfiguration.Load(args, typeof(ApplicationHost).Assembly);
        var builder = Host.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings
            {
                ApplicationName = typeof(ApplicationHost).Assembly.GetName().Name,
                ContentRootPath = AppContext.BaseDirectory,
            }
        );
        builder.Configuration.AddConfiguration(configuration);
        builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
        builder.Logging.AddConsole();
        var plugins = HostComposition.Configure(builder.Services, builder.Configuration, attachCliSession: true);
        IHost? host = null;
        try
        {
            host = builder.Build();
            plugins.Activate(host.Services);
            if (host.Services.GetService<AccountAuthority>() is { } authority)
            {
                authority.BindPluginProviders(plugins, host.Services);
                host.Services.GetRequiredService<HostComposition.CliPrincipalHolder>().Refresh();
            }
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
        || configuration.GetSection("Kestrel:Endpoints").GetChildren().Any();
}
