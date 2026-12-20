using System.Diagnostics.CodeAnalysis;
using System.Net;
using LazyTuiHub.Access;
using LazyTuiHub.Configuration;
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
    internal static IReadOnlyList<PluginSource> PluginSources(IConfiguration config, SqliteDatabase database)
    {
        if (!string.IsNullOrWhiteSpace(config["plugin-directory"]))
            return [new(Path.GetFullPath(config["plugin-directory"]!), Optional: false)];
        var bundled = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "plugins"))
        );
        var workspace = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(Path.Combine(database.DirectoryPath, "plugins"))
        );
        var comparison =
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        return string.Equals(bundled, workspace, comparison)
            ? [new(bundled, Optional: false)]
            : [new(bundled, Optional: false), new(workspace, Optional: true)];
    }

    internal static string WorkspaceDatabasePath(IConfiguration configuration)
    {
        var workspace = configuration[AppConfiguration.WorkspaceKey];
        if (string.IsNullOrWhiteSpace(workspace))
            throw new OptionsValidationException(
                AppConfiguration.WorkspaceKey,
                typeof(SqliteDatabase),
                ["Configure 'workspace' in config.toml or pass --workspace <directory>."]
            );
        return Path.Combine(Path.GetFullPath(workspace), "workspace.db");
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
        var database = new SqliteDatabase(WorkspaceDatabasePath(configuration));
        PluginRuntime? plugins = null;
        try
        {
            HostMigrations.Apply(database, new SchemaMigrator(database));
            var keys = new DirectoryInfo(Path.Combine(database.DirectoryPath, "keys"));
            services.AddDataProtection().PersistKeysToFileSystem(keys).SetApplicationName("LazyTuiHub");
            services.AddSingleton(TimeProvider.System);
            services.AddHttpContextAccessor();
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

            var worker = configuration.GetValue<bool>("worker");
            var enabled = configuration.GetValue<bool>("Access:Enabled");
            var authority = !worker
                ? new AccountAuthority(database, configuration, TimeProvider.System, accessEnabled: enabled)
                : null;
            if (authority is not null)
            {
                services.AddSingleton(authority);
                services.AddSingleton<IAuthorizationFlowService, AuthorizationFlowService>();
            }

            var sessionHolder = new CliPrincipalHolder(authority, configuration, attachCliSession);
            if (sessionHolder.Session is not null)
                services.AddSingleton(sessionHolder.Session);
            services.AddSingleton(sessionHolder);

            plugins = new PluginRuntime(
                database,
                configuration,
                PluginSources(configuration, database),
                new ResourceAccess(singleSpace: !enabled, sessionPrincipal: sessionHolder.GetPrincipal),
                Operations.WorkspaceCapabilities.Groups
            );
            plugins.Configure(services);
            services.AddSingleton(provider => new MediaTicketService(
                provider.GetRequiredService<IDataProtectionProvider>(),
                provider.GetRequiredService<ResourceAccess>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<IHttpContextAccessor>(),
                authority
            ));
            services.AddSingleton<IMediaTicketService>(provider => provider.GetRequiredService<MediaTicketService>());
            services.AddSingleton(_ => plugins);
            services.AddTransient(Operations.WorkspaceCapabilities.Create);
            services.AddTransient<PluginOperations>();
            services.AddTransient<WorkflowOperations>();
            services.AddTransient<Operations.ResourceOperations>();
            services.AddSingleton(plugins.Workflows);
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

    internal sealed class CliPrincipalHolder
    {
        private readonly AccountAuthority? authority;
        private readonly IConfiguration configuration;
        private readonly bool enabled;
        private AccessPrincipal? principal;

        public ClientSession? Session { get; }

        public CliPrincipalHolder(AccountAuthority? authority, IConfiguration configuration, bool attachCliSession)
        {
            this.authority = authority;
            this.configuration = configuration;
            enabled = attachCliSession && authority is not null;
            if (enabled && authority!.AccessEnabled)
            {
                Session = new ClientSession(configuration["Access:Session"]);
                Session.Changed += (_, _) => Refresh();
            }
            Refresh();
        }

        public AccessPrincipal? GetPrincipal() => Volatile.Read(ref principal);

        public void Refresh()
        {
            if (!enabled || authority is null)
                return;
            var space = configuration["Access:Space"];
            var selectedSpace = string.IsNullOrEmpty(space) ? null : space;
            if (!authority.AccessEnabled)
            {
                if (selectedSpace is null)
                {
                    Volatile.Write(ref principal, null);
                    return;
                }
                var env = new AccessRequestEnvironment(
                    IPAddress.Loopback,
                    DateTimeOffset.UtcNow,
                    IsHttps: false,
                    RequestedSpace: selectedSpace
                );
                Volatile.Write(ref principal, authority.AuthenticateEnvironment(env).Principal);
                return;
            }
            try
            {
                var authenticated = Session?.Token is { } token ? authority.Authenticate(token, selectedSpace) : null;
                Volatile.Write(ref principal, authenticated);
            }
            catch (AccessRequiredException)
            {
                Session?.SignOut();
                Volatile.Write(ref principal, null);
            }
        }
    }
}
