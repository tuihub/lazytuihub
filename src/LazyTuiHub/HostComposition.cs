using System.Diagnostics.CodeAnalysis;
using LazyTuiHub.Access;
using LazyTuiHub.Dao;
using LazyTuiHub.Execution;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace LazyTuiHub;

internal static class HostComposition
{
    internal static string PluginDirectory(IConfiguration config) =>
        config["plugin-directory"] ?? Path.Combine(AppContext.BaseDirectory, "plugins");

    internal static string WorkspacePath(IConfiguration configuration)
    {
        var path = configuration["database"];
#if CI_DISTRIBUTION
        path ??= Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LazyTuiHub",
            "workspace.db"
        );
#endif
        if (string.IsNullOrWhiteSpace(path))
            throw new OptionsValidationException(
                "database",
                typeof(SqliteDatabase),
                ["Pass --database <file> to open a local workspace."]
            );
        return path;
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "PluginRuntime owns and disposes the workspace database; startup failures dispose it here."
    )]
    public static PluginRuntime Configure(
        IServiceCollection services,
        IConfiguration configuration,
        bool attachCliSession = false
    )
    {
        var database = new SqliteDatabase(WorkspacePath(configuration));
        PluginRuntime? plugins = null;
        try
        {
            var hostMigrationState = HostMigrations.Apply(database, new SchemaMigrator(database));
            var keys = new DirectoryInfo(Path.Combine(database.DirectoryPath, "keys"));
            services.AddDataProtection().PersistKeysToFileSystem(keys).SetApplicationName("LazyTuiHub");
            ClusterConfiguration.Register(services, configuration);
            services.AddSingleton(_ =>
            {
                var client = configuration.GetValue<bool>("worker")
                    ? new HttpClient(
                        new HttpClientHandler
                        {
                            CheckCertificateRevocationList = true,
                            AllowAutoRedirect = false,
                            UseProxy = false,
                        }
                    )
                    : new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
                return client;
            });
            var enabled = configuration.GetValue<bool>("Access:Enabled");
            var authority =
                enabled && !configuration.GetValue<bool>("worker")
                    ? new AccountAuthority(database, configuration, TimeProvider.System)
                    : null;
            if (authority is not null)
                services.AddSingleton(authority);
            AccessPrincipal? principal = null;
            if (attachCliSession && authority is not null)
            {
                var session = new ClientSession(configuration["Access:Session"]);
                void SetPrincipal()
                {
                    var account = configuration["Access:Account"];
                    var selectedAccount = string.IsNullOrEmpty(account) ? null : account;
                    var authenticated = session.Token is { } token
                        ? authority.Authenticate(token, selectedAccount)
                        : null;
                    Volatile.Write(ref principal, authenticated);
                }
                try
                {
                    SetPrincipal();
                }
                catch (AccessRequiredException)
                {
                    session.SignOut();
                }
                session.Changed += (_, _) => SetPrincipal();
                services.AddSingleton(session);
            }
            plugins = new PluginRuntime(
                database,
                configuration,
                PluginDirectory(configuration),
                new ResourceAccess(singleAccount: !enabled, sessionPrincipal: () => Volatile.Read(ref principal)),
                Operations.WorkspaceCapabilities.Groups,
                hostMigrationState
            );
            plugins.Configure(services);
            services.AddSingleton(provider => new MediaTicketService(
                provider.GetRequiredService<IDataProtectionProvider>(),
                provider.GetRequiredService<ResourceAccess>(),
                TimeProvider.System,
                authority
            ));
            services.AddSingleton<IMediaTicketService>(provider => provider.GetRequiredService<MediaTicketService>());
            services.AddSingleton(_ => plugins);
            services.AddTransient(Operations.WorkspaceCapabilities.Create);
            services.AddTransient<PluginOperations>();
            services.AddTransient<WorkflowOperations>();
            services.AddSingleton(plugins.Workflows);
            services.AddSingleton(plugins.Retention);
            services.AddSingleton<IWorkflowExecutor>(plugins.Workflows);
            return plugins;
        }
        catch
        {
            if (plugins is not null)
                plugins.Dispose();
            else
                database.Dispose();
            throw;
        }
    }
}
