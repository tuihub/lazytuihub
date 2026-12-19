namespace LazyTuiHub.Sdk;

public interface IAuthProvider
{
    string Id { get; }
    int Order => 0;
    ClientAuthDescriptor GetClientDescriptor();
    AuthAttemptResult Authenticate(AccessRequestEnvironment environment);
}
