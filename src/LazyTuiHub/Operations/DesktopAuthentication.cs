using LazyTuiHub.Access;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Operations;

internal sealed class DesktopAuthentication(
    AccountAuthority authority,
    ClientSession session,
    IConfiguration configuration
) : IWorkspaceAuthentication
{
    private string? TargetAccount =>
        string.IsNullOrEmpty(configuration["Access:Account"]) ? null : configuration["Access:Account"];
    public ClientSession Session => session;

    public Task<WorkspaceIdentity> InspectAsync(CancellationToken token) =>
        Task.Run(
            () => authority.Inspect(session.Token ?? throw new Framework.AccessRequiredException(), TargetAccount),
            token
        );

    public async Task<WorkspaceIdentity> SignInAsync(string username, string password, CancellationToken token)
    {
        var issued = await Task.Run(() => authority.Login(username, password), token);
        session.SignIn(issued.Token);
        return authority.Inspect(issued.Token, TargetAccount);
    }

    public Task SignOutAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (session.Token is { } bearer)
            authority.RevokeSession(bearer);
        session.SignOut();
        return Task.CompletedTask;
    }
}
