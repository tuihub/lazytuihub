using LazyTuiHub.Client;
using LazyTuiHub.Interaction;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop.Connection;

public sealed class ConnectedWorkspace(IHost host, string target, bool isRemote)
{
    public IHost Host { get; } = host;
    public IServiceProvider Services => Host.Services;
    public string Target { get; } = target;
    public bool IsRemote { get; } = isRemote;
    public string Summary => $"{(IsRemote ? "Remote" : "Local Workspace")} · {Target}";
    public RemoteWorkspace? Remote => Services.GetService<RemoteWorkspace>();
    public IWorkspaceAuthentication? Authentication => Services.GetService<IWorkspaceAuthentication>();
    public ClientSession? Session => Authentication?.Session;

    public Task<WorkspaceIdentity> InspectAsync(CancellationToken token) => Authentication!.InspectAsync(token);

    public Task<WorkspaceIdentity> SignInAsync(string username, string password, CancellationToken token) =>
        Authentication!.SignInAsync(username, password, token);

    public Task SignOutAsync(CancellationToken token) => Authentication!.SignOutAsync(token);

    public async Task CloseAsync()
    {
        await Services.GetRequiredService<DesktopSession>().StopAsync();
        await Host.StopAsync(CancellationToken.None);
        if (Host is IAsyncDisposable asynchronous)
            await asynchronous.DisposeAsync();
        else
            Host.Dispose();
    }
}
