using System.Net;
using System.Net.Http.Headers;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;
using Tomlyn;

namespace LazyTuiHub.Client;

public sealed class RemoteWorkspace : IDisposable
{
    private readonly HttpClient http;
    private readonly SessionHandler handler;
    private readonly PluginAssemblies assemblies = new();
    public ClientSession Session { get; }

    public RemoteWorkspace(string endpoint, string? session, string? space, HttpMessageHandler? transport = null)
    {
        var address = WorkspaceEndpoint.Parse(endpoint);
        Session = new ClientSession(session);
        handler = new SessionHandler(address, Session)
        {
            InnerHandler = transport
                ?? new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true },
        };
        http = new HttpClient(handler, disposeHandler: false) { BaseAddress = address };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        if (!string.IsNullOrEmpty(space))
            http.DefaultRequestHeaders.Add("X-LazyTuiHub-Space", space);
    }

    public void Configure(IServiceCollection services, string directory, Action<string> report)
    {
        services.AddSingleton(http);
        services.AddSingleton(Session);
        services.AddSingleton(CapabilityGroup.For("access", () => new Sessions(this)));
        services.AddSingleton(provider => new CapabilityCatalog(provider.GetServices<CapabilityGroup>()));
        ConfigurePlugins(services, directory, report);
    }

    private void ConfigurePlugins(IServiceCollection services, string directory, Action<string> report)
    {
        IReadOnlyList<PluginSpec> specs;
        try
        {
            specs = PluginManifest.Read(directory, report);
        }
        catch (Exception error) when (error is IOException or System.Text.Json.JsonException or TomlException)
        {
            report(error.Message);
            return;
        }
        assemblies.Discover(directory, specs);
        var commands = new HashSet<string>(["access"], StringComparer.Ordinal);
        var present = specs.Where(spec =>
        {
            if (File.Exists(Path.Combine(directory, spec.Assembly)))
                return true;
            report($"Missing plugin '{spec.Id}'.");
            return false;
        });
        PluginLoadPlan.Configure(present, ConfigurePlugin, (spec, reason) =>
            report($"Could not configure '{spec.Id}': {reason}")
        );

        bool ConfigurePlugin(PluginSpec spec)
        {
            if (spec.EntryPoints.Client is not { } clientType)
                return true;
            try
            {
                var registration = new PluginServices(spec.Id);
                assemblies
                    .Load<IPluginFrontend>(Path.Combine(directory, spec.Assembly), clientType)
                    .Configure(registration);
                var conflict = registration.CapabilityTargets.Keys.FirstOrDefault(commands.Contains);
                if (conflict is not null)
                    throw new InvalidOperationException($"Command already registered: {conflict}.");
                commands.UnionWith(registration.CapabilityTargets.Keys);
                foreach (var service in registration.Services)
                    services.Add(service);
                foreach (var (name, target) in registration.CapabilityTargets)
                    services.AddSingleton(provider =>
                        CapabilityGroup.For(name, target.TargetType, () => target.Resolve(provider))
                    );
                return true;
            }
            catch (Exception error)
            {
                report($"Could not configure '{spec.Id}': {error.GetBaseException().Message}");
                return false;
            }
        }
    }

    private async Task<IssuedSession> AuthenticateAsync(string username, string password, CancellationToken token)
    {
        var result = await new SessionHttpClient(http).AuthenticateUserAsync(
            new() { Username = username, Password = password },
            token
        );
        Session.SignIn(result.Token);
        return new(result.Token, result.Space, result.ExpireTime.ToDateTimeOffset());
    }

    private async Task SignOutAsync(CancellationToken token)
    {
        var bearer = Session.Token;
        await new SessionHttpClient(http).RevokeSessionAsync(new(), token);
        if (bearer is not null)
            Session.SignOut(bearer);
    }

    public void Dispose()
    {
        assemblies.Dispose();
        http.Dispose();
        handler.Dispose();
    }

    private sealed class SessionHandler(Uri endpoint, ClientSession session) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (
                Uri.Compare(
                    request.RequestUri,
                    endpoint,
                    UriComponents.SchemeAndServer,
                    UriFormat.SafeUnescaped,
                    StringComparison.OrdinalIgnoreCase
                ) != 0
            )
                throw new InvalidOperationException("Workspace requests must use the connected server origin.");
            var requestToken = session.Token;
            if (requestToken is { } bearer)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized && requestToken is not null)
                session.SignOut(requestToken);
            return response;
        }
    }

    private sealed class Sessions(RemoteWorkspace workspace)
    {
        [Capability("Sign in to the remote account.")]
        public Task<IssuedSession> Login(string username, SecretInput password, CancellationToken token) =>
            workspace.AuthenticateAsync(username, password.Read(), token);

        [Capability("Revoke the current session.")]
        public Task Logout(CancellationToken token) => workspace.SignOutAsync(token);
    }
}
