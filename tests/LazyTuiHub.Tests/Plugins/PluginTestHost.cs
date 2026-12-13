using System.Diagnostics.CodeAnalysis;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Tests;

internal static class PluginTestHost
{
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "PluginRuntime takes ownership and disposes the SqliteDatabase instance."
    )]
    public static WebApplication Create(
        string database,
        HttpClient http,
        string? directory = null,
        Dictionary<string, string?>? configuration = null,
        ResourceAccess? access = null,
        Action<IServiceCollection>? configure = null,
        IReadOnlyList<PluginSpec>? specs = null
    )
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(configuration ?? []);
        builder.Services.AddGrpc();
        builder
            .Services.AddDataProtection()
            .PersistKeysToFileSystem(new(Path.Combine(Path.GetDirectoryName(database)!, "keys")));
        builder.Services.AddSingleton(http);
        var sqlite = new SqliteDatabase(database);
        PluginRuntime? plugins = null;
        try
        {
            plugins = new PluginRuntime(
                sqlite,
                builder.Configuration,
                directory ?? Path.Combine(AppContext.BaseDirectory, "plugins"),
                access
            );
            if (specs is null)
                plugins.Configure(builder.Services);
            else
                plugins.Configure(builder.Services, specs);
            builder.Services.AddSingleton(_ => plugins);
            builder.Services.AddSingleton(plugins.Workflows);
            builder.Services.AddSingleton(plugins.Retention);
            builder.Services.AddSingleton<IWorkflowExecutor>(plugins.Workflows);
            configure?.Invoke(builder.Services);
            var app = builder.Build();
            app.Services.GetRequiredService<PluginRuntime>().Activate(app.Services, app);
            return app;
        }
        catch
        {
            if (plugins is not null)
                plugins.Dispose();
            else
                sqlite.Dispose();
            throw;
        }
    }
}
