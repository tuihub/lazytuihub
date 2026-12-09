using System.Net;
using System.Net.Http.Headers;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Client;

public sealed class RemoteWorkspace : IWorkspaceAuthentication, IDisposable
{
    private readonly HttpClient http;
    private readonly SessionHandler handler;
    private readonly PluginAssemblies assemblies = new();
    public ClientSession Session { get; }
    public event EventHandler<RemoteConnectionChangedEventArgs>? ConnectionChanged;

    public RemoteWorkspace(string endpoint, string? session, string? account, HttpMessageHandler? transport = null)
    {
        var address = WorkspaceEndpoint.Parse(endpoint);
        Session = new ClientSession(session);
        handler = new SessionHandler(address, Session, status => ConnectionChanged?.Invoke(this, new(status)))
        {
            InnerHandler = transport
                ?? new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true },
        };
        http = new HttpClient(handler, disposeHandler: false) { BaseAddress = address };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        if (!string.IsNullOrEmpty(account))
            http.DefaultRequestHeaders.Add("X-LazyTuiHub-Account", account);
    }

    public IReadOnlyList<(string Owner, DeclaredPage Page)> Configure(
        IServiceCollection services,
        string directory,
        FrontendKind frontend,
        Action<string> report
    )
    {
        services.AddSingleton(http);
        services.AddSingleton<IWorkspaceAuthentication>(this);
        services.AddSingleton(Session);
        services.AddSingleton(CapabilityGroup.For("access", () => new Sessions(this)));
        services.AddSingleton(provider => new CapabilityCatalog(provider.GetServices<CapabilityGroup>()));
        return FrontendEntryPoints.ConfigureRemote(assemblies, directory, frontend, services, ["access"], report);
    }

    public async Task<WorkspaceIdentity> InspectAsync(CancellationToken token)
    {
        var result = await new SessionHttpClient(http).InspectSessionAsync(token);
        return new(
            result.Username,
            result.Account,
            result.ExpireTime.ToDateTimeOffset(),
            result.Grants.Select(grant => new WorkspaceGrant(grant.Uri, grant.CanRead, grant.CanWrite)).ToArray(),
            result.OwnsAccount
        );
    }

    public async Task<WorkspaceIdentity> SignInAsync(string username, string password, CancellationToken token)
    {
        await AuthenticateAsync(username, password, token);
        return await InspectAsync(token);
    }

    private async Task<IssuedSession> AuthenticateAsync(string username, string password, CancellationToken token)
    {
        var result = await new SessionHttpClient(http).AuthenticateUserAsync(
            new() { Username = username, Password = password },
            token
        );
        Session.SignIn(result.Token);
        return new(result.Token, result.Account, result.ExpireTime.ToDateTimeOffset());
    }

    public async Task SignOutAsync(CancellationToken token)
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

    private sealed class SessionHandler(Uri endpoint, ClientSession session, Action<RemoteConnectionStatus> report)
        : DelegatingHandler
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
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                if (
                    response.StatusCode == HttpStatusCode.Unauthorized
                    && requestToken is not null
                    && session.SignOut(requestToken)
                )
                {
                    report(RemoteConnectionStatus.AuthenticationRequired);
                }
                else if (response.StatusCode >= HttpStatusCode.InternalServerError)
                    report(RemoteConnectionStatus.Interrupted);
                else if (response.IsSuccessStatusCode)
                    report(RemoteConnectionStatus.Connected);
                return response;
            }
            catch (Exception error)
                when (error is HttpRequestException
                    || error is OperationCanceledException && !cancellationToken.IsCancellationRequested
                )
            {
                report(RemoteConnectionStatus.Interrupted);
                throw;
            }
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
