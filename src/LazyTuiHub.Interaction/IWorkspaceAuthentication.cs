namespace LazyTuiHub.Interaction;

public interface IWorkspaceAuthentication
{
    ClientSession Session { get; }
    Task<WorkspaceIdentity> InspectAsync(CancellationToken token);
    Task<WorkspaceIdentity> SignInAsync(string username, string password, CancellationToken token);
    Task SignOutAsync(CancellationToken token);
}
