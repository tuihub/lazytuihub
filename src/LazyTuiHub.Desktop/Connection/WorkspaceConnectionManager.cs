using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class WorkspaceConnectionManager : ObservableObject, IAsyncDisposable
{
    private readonly Func<string[], Action<IServiceCollection>, IHost> factory;
    private readonly string[] startupArgs;
    private readonly Action<IServiceCollection> configure;
    private readonly DesktopSession transitions = new();
    private ClientSession? interactiveSignIn;
    private CancellationTokenSource? expiration;
    private string[] currentArgs = [];
    private bool requiresFreshSession;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentTarget), nameof(IsRemote), nameof(RequiresAuthentication))]
    private ConnectedWorkspace? current;

    [ObservableProperty]
    private WorkspaceConnectionState state;

    [ObservableProperty]
    private WorkspaceIdentity? identity;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool isInterrupted;

    [ObservableProperty]
    private bool sessionExpired;

    [ObservableProperty]
    private string? requestedTarget;

    [ObservableProperty]
    private bool requestedIsRemote;
    public RecentConnections Recent { get; }
    public string CurrentTarget => Current?.Target ?? string.Empty;
    public bool IsRemote => Current?.IsRemote == true;
    public bool RequiresAuthentication => Current?.Session is not null;
    public string Username => Identity?.Username ?? string.Empty;
    public string Account => Identity?.Account ?? string.Empty;
    public DateTimeOffset? Expires => Identity?.Expires;

    public WorkspaceConnectionManager(
        Func<string[], Action<IServiceCollection>, IHost> factory,
        string[] startupArgs,
        Action<IServiceCollection> configure,
        string? recentConnectionsPath = null
    )
    {
        this.factory = factory;
        this.startupArgs = startupArgs;
        this.configure = configure;
        Recent = new(recentConnectionsPath);
        try
        {
            Recent.Load();
        }
        catch (Exception error)
            when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ErrorMessage = $"Could not load recent connections: {error.Message}";
        }
    }

    public async Task InitializeAsync(CancellationToken token = default)
    {
        using var options = new ConfigurationManager();
        options.AddEnvironmentVariables().AddCommandLine(startupArgs);
        var endpoint = options["endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
            endpoint = null;
        var database = options["database"];
        if (endpoint is null && string.IsNullOrWhiteSpace(database))
            return;
        try
        {
            await OpenAsync(endpoint ?? Path.GetFullPath(database!), endpoint is not null, true, token);
        }
        catch (Exception error)
        {
            ErrorMessage = error.GetBaseException().Message;
        }
    }

    public Task OpenLocalAsync(string path, CancellationToken token = default) =>
        OpenAsync(Path.GetFullPath(path), false, false, token);

    public Task ConnectRemoteAsync(string endpoint, CancellationToken token = default) =>
        OpenAsync(ValidateEndpoint(endpoint), true, false, token);

    public static string ValidateEndpoint(string endpoint) => WorkspaceEndpoint.Parse(endpoint).AbsoluteUri;

    private async Task OpenAsync(
        string target,
        bool remote,
        bool startup,
        CancellationToken token,
        string[]? reopenArgs = null
    )
    {
        await SwitchWorkspaceAsync(token);
        RequestedIsRemote = remote;
        RequestedTarget = target;
        State = WorkspaceConnectionState.Opening;
        try
        {
            var targetOption = remote ? "--endpoint" : "--database";
            var args = reopenArgs;
            if (args is null)
                args = startup
                    ? [.. startupArgs, targetOption, target]
                    : ConnectionArguments.ForTarget(startupArgs, target, remote);
            var host = await Task.Run(() => factory(args, configure), token);
            currentArgs = args;
            requiresFreshSession = false;
            Current = new(host, target, remote);
            await host.StartAsync(token);
            if (Current.Session is { } session)
                session.Changed += SessionChanged;
            if (Current.Remote is { } connection)
                connection.ConnectionChanged += RemoteChanged;
            if (Current.Session is { Token: not null })
            {
                try
                {
                    SetIdentity(await Current.InspectAsync(token));
                }
                catch (SessionApiException error) when (error.StatusCode == (int)HttpStatusCode.Unauthorized)
                {
                    Current.Session.SignOut();
                }
                catch (AccessRequiredException)
                {
                    Current.Session.SignOut();
                }
            }
            State = Current.Session is { Token: null }
                ? WorkspaceConnectionState.AuthenticationRequired
                : WorkspaceConnectionState.Connected;
            Remember();
        }
        catch
        {
            await SwitchWorkspaceAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task SwitchWorkspaceAsync(CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (expiration is not null)
            await expiration.CancelAsync();
        if (Current is { } previous)
        {
            if (previous.Session is { } session)
                session.Changed -= SessionChanged;
            if (previous.Remote is { } remote)
                remote.ConnectionChanged -= RemoteChanged;
            State = WorkspaceConnectionState.Opening;
            await previous.CloseAsync();
        }
        Current = null;
        currentArgs = [];
        requiresFreshSession = false;
        SetIdentity(null);
        IsInterrupted = false;
        SessionExpired = false;
        ErrorMessage = null;
        State = WorkspaceConnectionState.Unconnected;
    }

    public async Task SignInAsync(string username, string password, CancellationToken token = default)
    {
        if (requiresFreshSession || State == WorkspaceConnectionState.Connected)
            await ReopenAsync(token);
        var workspace = Current ?? throw new InvalidOperationException("Choose a workspace before signing in.");
        interactiveSignIn = workspace.Session;
        try
        {
            SetIdentity(await workspace.SignInAsync(username, password, token));
        }
        finally
        {
            interactiveSignIn = null;
        }
        SessionExpired = false;
        ErrorMessage = null;
        State = WorkspaceConnectionState.Connected;
        Remember();
    }

    public async Task SignOutAsync(CancellationToken token = default)
    {
        if (Current is null)
            return;
        await Current.SignOutAsync(token);
        await ReopenAsync(token);
    }

    public async Task ReconnectAsync(CancellationToken token = default)
    {
        if (Current is null)
            return;
        SetIdentity(await Current.InspectAsync(token));
        IsInterrupted = false;
    }

    private Task ReopenAsync(CancellationToken token)
    {
        var workspace = Current!;
        return OpenAsync(
            workspace.Target,
            workspace.IsRemote,
            false,
            token,
            ConnectionArguments.WithSession(currentArgs, null)
        );
    }

    private void Remember()
    {
        if (Current is null)
            return;
        try
        {
            Recent.Remember(new(Current.Target, Current.IsRemote, Username));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"Connected, but could not save recent connections: {error.Message}";
        }
    }

    public async ValueTask DisposeAsync()
    {
        await transitions.StopAsync();
        await SwitchWorkspaceAsync(CancellationToken.None);
        transitions.Dispose();
    }
}
