using System.Security.Cryptography;
using System.Text;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.TestCompute;

internal sealed class TestComputePlugin : IApplicationPlugin
{
    private const string Module = "builtin";

    public void Configure(PluginRegistration registration) =>
        registration.RegisterNodes = (nodes, _) => Register(nodes);

    private static void Register(NodeRegistration registry)
    {
        StreamNodes.Source<string>(registry, "builtin.text", Module, (context, _) =>
            new[] { new DataPacket<string>(context.Node.Settings.GetProperty("text").GetString()!) }.ToAsyncEnumerable()
        );
        registry.RegisterRepeatable<string, string>(
            new(
                "builtin.text-digest",
                Module,
                [PortDescriptor.Stream<string>(StreamNodes.Input)],
                [PortDescriptor.Stream<string>(StreamNodes.Output)]
            ),
            (value, _, _) => Task.FromResult(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value))))
        );
        StreamNodes.RegisterOutput<string>(registry, "builtin.output-text", Module);
    }
}
