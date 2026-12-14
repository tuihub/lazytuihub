using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

public static class AudioProviderRegistration
{
    public static void AddAudioProvider(
        this PluginRegistration registration,
        string providerKey,
        Func<IServiceProvider, IAudioCatalog> catalogResolver
    )
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);
        ArgumentNullException.ThrowIfNull(catalogResolver);

        registration.DataTypes.Add($"{providerKey}.audio-work");
        registration.RegisterNodes += (nodeRegistry, services) =>
        {
            var catalog = catalogResolver(services);
            BindCatalogNode<AudioCatalogMetadata[]>(nodeRegistry, providerKey, "search", catalog.SearchAsync);
            BindCatalogNode<AudioCatalogMetadata>(nodeRegistry, providerKey, "lookup", catalog.LookupAsync);
        };

        var ownerPlugin = registration.Id;
        registration.Workflows.Add(ComposeWorkflow(providerKey, ownerPlugin, "search", storeInLibrary: false));
        registration.Workflows.Add(ComposeWorkflow(providerKey, ownerPlugin, "lookup", storeInLibrary: false));
        registration.Workflows.Add(ComposeWorkflow(providerKey, ownerPlugin, "import", storeInLibrary: true));

        registration.AddCapabilities($"{providerKey}-audio", sp => new AudioProviderOperations(
            providerKey,
            sp.GetRequiredService<IWorkflowExecutor>()
        ));
    }

    private static void BindCatalogNode<TOutput>(
        NodeRegistration nodeRegistry,
        string providerKey,
        string verb,
        Func<string, CancellationToken, Task<TOutput>> handler
    )
        where TOutput : notnull =>
        nodeRegistry.RegisterRepeatable<string, TOutput>(
            new(
                $"{providerKey}.audio.{verb}",
                providerKey,
                [PortDescriptor.Stream<string>(StreamNodes.Input)],
                [PortDescriptor.Stream<TOutput>(StreamNodes.Output)]
            ),
            (queryText, _, ct) => handler(queryText, ct)
        );

    private static PipelineDefinition ComposeWorkflow(
        string providerKey,
        string ownerPlugin,
        string verb,
        bool storeInLibrary
    )
    {
        var sourceNodeVerb = storeInLibrary ? "lookup" : verb;
        var stages = new List<PipelineNode>
        {
            PipelineNode.Create("source", $"{providerKey}.audio.{sourceNodeVerb}", pluginId: ownerPlugin),
        };
        if (storeInLibrary)
        {
            stages.Add(PipelineNode.Create("prepare", "audio.prepare-import", pluginId: PluginProject.Id));
            stages.Add(PipelineNode.Create("store", "audio.store", pluginId: PluginProject.Id));
        }
        return StreamWorkflow.Chain($"{providerKey}.audio.{verb}", stages, boundaryInput: true, boundaryOutput: true);
    }
}
