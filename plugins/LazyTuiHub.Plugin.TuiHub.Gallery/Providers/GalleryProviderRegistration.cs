using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public static class GalleryProviderRegistration
{
    private const string SearchAction = "search";
    private const string LookupAction = "lookup";
    private const string ImportAction = "import";

    public static void AddGalleryProvider(
        this PluginRegistration registration,
        string provider,
        Func<IServiceProvider, IGalleryCatalog> resolve
    )
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(resolve);

        registration.DataTypes.Add(provider + ".gallery-item");
        registration.RegisterNodes += (nodes, services) =>
        {
            var catalog = resolve(services);
            RegisterGalleryNode<GalleryCatalogMetadata[]>(nodes, provider, SearchAction, catalog.SearchAsync);
            RegisterGalleryNode<GalleryCatalogMetadata>(nodes, provider, LookupAction, catalog.LookupAsync);
        };

        registration.Workflows.Add(BuildGalleryWorkflow(provider, registration.Id, SearchAction));
        registration.Workflows.Add(BuildGalleryWorkflow(provider, registration.Id, LookupAction));
        registration.Workflows.Add(BuildGalleryWorkflow(provider, registration.Id, ImportAction));

        registration.AddCapabilities(provider + "-gallery", services => new GalleryProviderOperations(
            provider,
            services.GetRequiredService<IWorkflowExecutor>()
        ));
    }

    private static void RegisterGalleryNode<T>(
        NodeRegistration nodes,
        string provider,
        string action,
        Func<string, CancellationToken, Task<T>> execute
    )
        where T : notnull =>
        nodes.RegisterRepeatable<string, T>(
            new(
                provider + ".gallery." + action,
                provider,
                [PortDescriptor.Stream<string>(StreamNodes.Input)],
                [PortDescriptor.Stream<T>(StreamNodes.Output)]
            ),
            (input, _, token) => execute(input, token)
        );

    private static PipelineDefinition BuildGalleryWorkflow(string provider, string pluginId, string action)
    {
        var sourceAction = string.Equals(action, SearchAction, StringComparison.Ordinal) ? SearchAction : LookupAction;
        var nodes = new List<PipelineNode>
        {
            PipelineNode.Create("provider", provider + ".gallery." + sourceAction, pluginId: pluginId),
        };
        if (string.Equals(action, ImportAction, StringComparison.Ordinal))
        {
            nodes.Add(PipelineNode.Create("prepare", "gallery.prepare-import", pluginId: PluginProject.Id));
            nodes.Add(PipelineNode.Create("store", "gallery.store", pluginId: PluginProject.Id));
        }
        return StreamWorkflow.Chain(provider + ".gallery." + action, nodes, boundaryInput: true, boundaryOutput: true);
    }
}
