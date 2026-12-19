using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using LazyTuiHub.Web.Access;
using LazyTuiHub.Web.Endpoints;
using LazyTuiHub.Web.Events;
using LazyTuiHub.Web.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LazyTuiHub.Web;

public static class WebHostExtensions
{
    public static IServiceCollection AddLazyTuiHubWeb(this IServiceCollection services)
    {
        services.TryAddSingleton<WebEventBroadcaster>();
        services.TryAddSingleton<IWebEventBroadcaster>(provider => provider.GetRequiredService<WebEventBroadcaster>());
        services.TryAddSingleton<WebAssetStore>();
        services.TryAddSingleton<IWebSessionInspector, LocalSessionInspector>();
        services.TryAddSingleton<IAccountManagement, DisabledAccountManagement>();
        return services;
    }

    public static WebApplication MapLazyTuiHubWeb(this WebApplication app, IEndpointRouteBuilder api)
    {
        api.MapGrpcService<ControlServiceEndpoint>();
        WebEventBroadcaster.Map(api);
        WebShellHosting.Map(app);
        return app;
    }

    private sealed class LocalSessionInspector : IWebSessionInspector
    {
        public bool AccessEnabled => false;
        public ClientAuthDescriptor AuthDescriptor { get; } = new(ClientAuthDescriptor.NoneMode, "local", "Local");
        public string PermissionProviderId => "local";

        public Interaction.WorkspaceIdentity? Inspect(Microsoft.AspNetCore.Http.HttpContext context) => null;

        public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(Microsoft.AspNetCore.Http.HttpContext context) =>
            [new(ResourceAccess.LocalSpace, "Local Space", IsDefault: true, CanManage: true)];
    }

    private sealed class DisabledAccountManagement : IAccountManagement
    {
        private const string DisabledMessage = "Access control is disabled on this workspace.";

        public bool AccessEnabled => false;

        public AccessManagementSnapshot Inspect() => new(false, false, false, false, [], [], [], []);

        public AccessibleSpace CreateWorkspaceSpace(
            string displayName,
            string? spaceId = null,
            bool isShared = false
        ) => throw new InvalidOperationException(DisabledMessage);

        public ManagedUserRecord AddUser(string username, string password) =>
            throw new InvalidOperationException(DisabledMessage);

        public ManagedDeviceRecord AssignDeviceOwner(string device, string username) =>
            throw new InvalidOperationException(DisabledMessage);

        public IssuedGrantRecord ConfigureGrant(
            string subject,
            string uri,
            AccessMode mode,
            string subjectKind = "principal",
            bool isDeny = false
        ) => throw new InvalidOperationException(DisabledMessage);

        public IssuedApiKeyRecord CreateApiKey(
            string displayName,
            AccessMode maxMode,
            string? scopedSpace = null,
            int? ttlHours = null
        ) => throw new InvalidOperationException(DisabledMessage);

        public void RevokeApiKey(string keyId) => throw new InvalidOperationException(DisabledMessage);
    }
}
