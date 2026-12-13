using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class PipelineTests
{
    private static readonly TimeSpan DeadlockGuard = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task BroadcastSharesPayloadsAndBackpressuresTheSource()
    {
        using var stopping = new CancellationTokenSource(DeadlockGuard);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thirdProduced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var payloads = Enumerable.Range(0, 20).Select(value => new Payload(value)).ToArray();
        var fast = new List<Payload>();
        var slow = new List<Payload>();
        var produced = 0;
        var registry = new NodeRegistry();
        StreamNodes.Source<Payload>(registry.Registration, "source", "first-business", (_, _) => payloads
                .Select(payload =>
                {
                    if (Interlocked.Increment(ref produced) == 3)
                        thirdProduced.TrySetResult();
                    return new DataPacket<Payload>(payload);
                })
                .ToAsyncEnumerable());
        StreamNodes.Sink<Payload>(registry.Registration, "slow", "second-business", async (packet, _, token) =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(token);
            slow.Add(packet.Value);
        });
        StreamNodes.Sink<Payload>(registry.Registration, "fast", "third-business", (packet, _, _) =>
        {
            fast.Add(packet.Value);
            return ValueTask.CompletedTask;
        });
        var definition = new PipelineDefinition(
            "broadcast",
            [
                PipelineNode.Create("source", "source"),
                PipelineNode.Create("slow", "slow"),
                PipelineNode.Create("fast", "fast"),
            ],
            [new("source", "output", "slow", "input"), new("source", "output", "fast", "input")],
            BufferCapacity: 1
        );
        var run = new PipelineRunner(registry).RunAsync(definition, cancellationToken: stopping.Token);
        try
        {
            await entered.Task.WaitAsync(stopping.Token);
            await thirdProduced.Task.WaitAsync(stopping.Token);
            Assert.InRange(Volatile.Read(ref produced), 1, 3);
            Assert.False(run.IsCompleted);
        }
        finally
        {
            release.TrySetResult();
        }
        await run.WaitAsync(stopping.Token);
        Assert.Equal(payloads.Length, fast.Count);
        Assert.Equal(payloads.Length, slow.Count);
        for (var i = 0; i < payloads.Length; i++)
        {
            Assert.Same(payloads[i], fast[i]);
            Assert.Same(payloads[i], slow[i]);
        }
    }

    [Fact]
    public async Task FailureCancelsAConsumerBlockedOnAnotherBranch()
    {
        using var stopping = new CancellationTokenSource(DeadlockGuard);
        var registry = new NodeRegistry();
        StreamNodes.Source<string>(registry.Registration, "source", "test", (_, _) =>
            Enumerable.Repeat(new DataPacket<string>("item"), 100).ToAsyncEnumerable()
        );
        StreamNodes.Sink<string>(registry.Registration, "fail", "test", (_, _, _) =>
            ValueTask.FromException(new InvalidOperationException("broken node"))
        );
        StreamNodes.Sink<string>(registry.Registration, "blocked", "test", async (_, _, token) =>
            await Task.Delay(Timeout.Infinite, token)
        );
        var definition = new PipelineDefinition(
            "failure",
            [
                PipelineNode.Create("source", "source"),
                PipelineNode.Create("failure", "fail"),
                PipelineNode.Create("blocked", "blocked"),
            ],
            [new("source", "output", "blocked", "input"), new("source", "output", "failure", "input")],
            BufferCapacity: 1
        );
        var failure = await Assert.ThrowsAsync<PipelineExecutionException>(() =>
            new PipelineRunner(registry)
                .RunAsync(definition, cancellationToken: stopping.Token)
                .WaitAsync(stopping.Token)
        );
        Assert.Equal("failure", failure.NodeId);
        Assert.IsType<InvalidOperationException>(failure.InnerException);
    }

    [Fact]
    public async Task FanInCompletesOnlyAfterEveryProducerFinishes()
    {
        using var stopping = new CancellationTokenSource(DeadlockGuard);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var values = new List<string>();
        var registry = new NodeRegistry();
        StreamNodes.Source<string>(registry.Registration, "first", "test", (_, _) =>
            new[] { new DataPacket<string>("first") }.ToAsyncEnumerable()
        );
        StreamNodes.Source<string>(registry.Registration, "second", "test", (_, token) => Delayed(token));
        StreamNodes.Sink<string>(registry.Registration, "sink", "test", (packet, _, _) =>
        {
            values.Add(packet.Value);
            received.TrySetResult();
            return ValueTask.CompletedTask;
        });
        var definition = new PipelineDefinition(
            "merge",
            [PipelineNode.Create("a", "first"), PipelineNode.Create("b", "second"), PipelineNode.Create("out", "sink")],
            [new("a", "output", "out", "input"), new("b", "output", "out", "input")],
            BufferCapacity: 1
        );
        var run = new PipelineRunner(registry).RunAsync(definition, cancellationToken: stopping.Token);
        await received.Task.WaitAsync(stopping.Token);
        Assert.False(run.IsCompleted);
        release.TrySetResult();
        await run.WaitAsync(stopping.Token);
        Assert.Equal(["first", "second"], values);

        async IAsyncEnumerable<DataPacket<string>> Delayed([EnumeratorCancellation] CancellationToken token)
        {
            await release.Task.WaitAsync(token);
            yield return new("second");
        }
    }

    [Fact]
    public async Task InvalidTypesAndCyclesAreRejectedBeforeSourcesRun()
    {
        var started = false;
        var registry = new NodeRegistry();
        StreamNodes.Source<string>(registry.Registration, "source", "test", (_, _) =>
        {
            started = true;
            return new[] { new DataPacket<string>("text") }.ToAsyncEnumerable();
        });
        StreamNodes.Transform<string, string>(registry.Registration, "pass", "test", (packet, _, _) =>
            new[] { packet }.ToAsyncEnumerable()
        );
        StreamNodes.Sink<Uri>(registry.Registration, "uri", "test", (_, _, _) => ValueTask.CompletedTask);
        StreamNodes.Sink<string>(registry.Registration, "sink", "test", (_, _, _) => ValueTask.CompletedTask);
        var runner = new PipelineRunner(registry);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            runner.RunAsync(
                new PipelineDefinition(
                    "bad type",
                    [PipelineNode.Create("source", "source"), PipelineNode.Create("out", "uri")],
                    [new("source", "output", "out", "input")]
                ),
                cancellationToken: TestContext.Current.CancellationToken
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(() =>
            runner.RunAsync(
                new PipelineDefinition(
                    "cycle",
                    [
                        PipelineNode.Create("source", "source"),
                        PipelineNode.Create("a", "pass"),
                        PipelineNode.Create("b", "pass"),
                        PipelineNode.Create("out", "sink"),
                    ],
                    [
                        new("source", "output", "a", "input"),
                        new("a", "output", "b", "input"),
                        new("b", "output", "a", "input"),
                        new("b", "output", "out", "input"),
                    ]
                ),
                cancellationToken: TestContext.Current.CancellationToken
            )
        );
        Assert.False(started);
    }

    private sealed record Payload(int Value);

    [Fact]
    public async Task TypedLibraryNodesPreserveBusinessPayloadReferences()
    {
        var payload = new Payload(42);
        var reference = new DataReference("example.payload", "42");
        DataPacket? captured = null;
        var registry = new NodeRegistry();
        StreamNodes.RegisterOutput<Payload>(registry.Registration, "capture", "tests");
        StreamNodes.Source<Payload>(registry.Registration, "source", "business", (_, _) =>
            new[] { new DataPacket<Payload>(payload, reference) }.ToAsyncEnumerable()
        );
        var runner = new PipelineRunner(registry);
        var plan = await runner.CreatePlanAsync(
            new(
                "typed",
                [PipelineNode.Create("source", "source"), PipelineNode.Create("out", "capture")],
                [new("source", "output", "out", "input")]
            ),
            TestContext.Current.CancellationToken
        );
        Assert.All(plan.Nodes, node => Assert.Equal("local", node.Instance));
        await runner.RunAsync(
            plan,
            new(
                Output: (packet, _) =>
                {
                    captured = packet;
                    return ValueTask.CompletedTask;
                }
            ),
            TestContext.Current.CancellationToken
        );
        Assert.Same(payload, captured!.Payload);
        Assert.Equal(reference, captured.Reference);
    }

    [Fact]
    public async Task InstanceResourcesAndPerRunNodeRequirementsSteerRepeatablePlacement()
    {
        var token = TestContext.Current.CancellationToken;
        var workerRegistry = new NodeRegistry();
        workerRegistry.Registration.RegisterRepeatable<string, string>(
            new(
                "test.tag",
                "test",
                [PortDescriptor.Stream<string>(StreamNodes.Input)],
                [PortDescriptor.Stream<string>(StreamNodes.Output)]
            ),
            (value, _, _) => Task.FromResult("local:" + value)
        );
        var workerA = new LoopbackPeer("worker-a", value => "a:" + value);
        var workerB = new LoopbackPeer("worker-b", value => "b:" + value);
        var topology = new ExecutionTopology("coord", new HashSet<string>(StringComparer.Ordinal), [workerA, workerB]);
        Assert.Contains(ExecutionTopology.InstanceResource("coord"), topology.Resources);

        var runner = new PipelineRunner(workerRegistry, topology);
        var definition = new PipelineDefinition(
            "targeted",
            [PipelineNode.Create("tag", "test.tag")],
            [],
            Inputs: [new("tag", StreamNodes.Input)],
            Outputs: [new("tag", StreamNodes.Output)]
        );
        var outputs = new List<string>();
        await runner.RunAsync(
            definition,
            new PipelineContext(
                Input: "ping",
                Output: (packet, _) =>
                {
                    outputs.Add((string)packet.Payload);
                    return ValueTask.CompletedTask;
                },
                NodeRequirements: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["tag"] = [ExecutionTopology.InstanceResource("worker-b")],
                }
            ),
            token
        );
        Assert.Equal(["b:ping"], outputs);
    }

    [Fact]
    public async Task BoundaryPortsDeliverDirectInputsAndOutputsWithoutWrapperNodes()
    {
        var token = TestContext.Current.CancellationToken;
        var registry = new NodeRegistry();
        registry.Registration.RegisterRepeatable<string, string>(
            new(
                "test.upper",
                "test",
                [PortDescriptor.Stream<string>(StreamNodes.Input)],
                [PortDescriptor.Stream<string>(StreamNodes.Output)]
            ),
            (value, _, _) => Task.FromResult(value.ToUpperInvariant())
        );
        var runner = new PipelineRunner(registry);
        var definition = new PipelineDefinition(
            "boundary-upper",
            [PipelineNode.Create("upper", "test.upper")],
            [],
            Inputs: [new("upper", StreamNodes.Input)],
            Outputs: [new("upper", StreamNodes.Output)]
        );
        var direct = new List<string>();
        await runner.RunAsync(definition, new PipelineContext(Input: "hello", Output: (packet, _) =>
            {
                direct.Add((string)packet.Payload);
                return ValueTask.CompletedTask;
            }), token);
        Assert.Equal(["HELLO"], direct);

        var explicitBatch = new List<string>();
        await runner.RunAsync(
            definition,
            new PipelineContext(
                Output: (packet, _) =>
                {
                    explicitBatch.Add((string)packet.Payload);
                    return ValueTask.CompletedTask;
                },
                BoundaryInputs: new Dictionary<PipelinePort, IReadOnlyList<DataPacket>>
                {
                    [new("upper", StreamNodes.Input)] = [new DataPacket<string>("one"), new DataPacket<string>("two")],
                }
            ),
            token
        );
        Assert.Equal(["ONE", "TWO"], explicitBatch);
    }

    [Fact]
    public async Task RemotePacketOperationsSupportZeroInputSourcesAndMultiPortExpansion()
    {
        var token = TestContext.Current.CancellationToken;
        var coordinator = new NodeRegistry();
        var worker = new NodeRegistry();

        RegisterNodes(coordinator, "local");
        RegisterNodes(worker, "remote");

        var peer = new RegistryPeer("worker-1", worker, ["test.source", "test.expand"]);
        var topology = new ExecutionTopology("coord", new HashSet<string>(StringComparer.Ordinal), [peer]);
        var runner = new PipelineRunner(coordinator, topology);
        var definition = new PipelineDefinition(
            "remote-multiport",
            [
                PipelineNode.Create("src", "test.source") with
                {
                    Requires = [ExecutionTopology.InstanceResource("worker-1")],
                },
                PipelineNode.Create("expand", "test.expand") with
                {
                    Requires = [ExecutionTopology.InstanceResource("worker-1")],
                },
            ],
            [new("src", "items", "expand", "input")],
            Outputs: [new("expand", "primary"), new("expand", "audit")]
        );

        var primary = new List<string>();
        var audit = new List<int>();
        await runner.RunAsync(
            definition,
            new PipelineContext(
                Output: (packet, _) =>
                {
                    if (packet.Payload is string text)
                        primary.Add(text);
                    else if (packet.Payload is int count)
                        audit.Add(count);
                    return ValueTask.CompletedTask;
                }
            ),
            token
        );
        Assert.Equal(["remote:a#1", "remote:a#2", "remote:b#1", "remote:b#2"], primary);
        Assert.Equal([2, 2], audit);

        static void RegisterNodes(NodeRegistry registry, string tag)
        {
            registry.Registration.RegisterRepeatableSource(
                new("test.source", "test", [], [PortDescriptor.Stream<string>("items")]),
                (_, _) =>
                    Task.FromResult<IReadOnlyList<PortPacket>>([
                        new("items", new DataPacket<string>("a")),
                        new("items", new DataPacket<string>("b")),
                    ])
            );
            registry.Registration.RegisterRepeatableMultiPort(
                new(
                    "test.expand",
                    "test",
                    [PortDescriptor.Stream<string>("input")],
                    [PortDescriptor.Stream<string>("primary"), PortDescriptor.Stream<int>("audit")]
                ),
                (input, _, _) =>
                {
                    var text = ((DataPacket<string>)input.Packet).Value;
                    return Task.FromResult<IReadOnlyList<PortPacket>>([
                        new("primary", new DataPacket<string>($"{tag}:{text}#1")),
                        new("primary", new DataPacket<string>($"{tag}:{text}#2")),
                        new("audit", new DataPacket<int>(2)),
                    ]);
                }
            );
        }
    }

    [Fact]
    public async Task CoreHttpFetchSupportsCustomMethodHeadersBodyAndResponseMetadata()
    {
        var token = TestContext.Current.CancellationToken;
        using var workspace = new PluginWorkspace();
        using var handler = new EchoFetchHandler();
        using var http = new HttpClient(handler);
        await using var app = PluginTestHost.Create(workspace.Database, http);
        var workflows = app.Services.GetRequiredService<WorkflowRuntime>();
        workflows.Register(
            new(
                "test.fetch-post",
                [PipelineNode.Create("fetch", "builtin.http-fetch")],
                [],
                Inputs: [new("fetch", StreamNodes.Input)],
                Outputs: [new("fetch", StreamNodes.Output)]
            )
        );
        var request = new FetchRequest(
            new Uri("https://example.test/items"),
            new DataReference("test.item", "1"),
            Method: "POST",
            Headers: new Dictionary<string, string>(StringComparer.Ordinal) { ["X-Custom-Token"] = "abc-123" },
            Body: Encoding.UTF8.GetBytes("{\"hello\":\"world\"}"),
            ContentType: "application/json"
        );
        var results = new List<HttpDocument>();
        await workflows.RunAsync("test.fetch-post", new PipelineContext(Input: request, Output: (packet, _) =>
            {
                results.Add((HttpDocument)packet.Payload);
                return ValueTask.CompletedTask;
            }), token);
        var document = Assert.Single(results);
        Assert.Equal(HttpMethod.Post, handler.ObservedMethod);
        Assert.Equal("abc-123", handler.ObservedHeader);
        Assert.Equal("{\"hello\":\"world\"}", handler.ObservedBody);
        Assert.Equal((int)HttpStatusCode.Created, document.StatusCode);
        Assert.Contains("application/json", document.ContentType, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("hit", document.Headers?["X-Trace"]);
        Assert.Equal("{\"ok\":true}", Encoding.UTF8.GetString(document.Content.Span));
    }

    private sealed class LoopbackPeer(string instance, Func<string, string> transform) : IExecutionPeer
    {
        public string Endpoint => $"https://{instance}.local";

        public Task<WorkerInventory> InspectAsync(CancellationToken token) =>
            Task.FromResult(
                new WorkerInventory(
                    instance,
                    new HashSet<string>(StringComparer.Ordinal),
                    new HashSet<string>(StringComparer.Ordinal) { "test.tag" },
                    new HashSet<string>(StringComparer.Ordinal)
                )
            );

        public Task<IReadOnlyList<WirePacket>> InvokeAsync(
            string instanceName,
            string operation,
            IReadOnlyList<string> requirements,
            PacketExecutionMode mode,
            JsonElement settings,
            IReadOnlyList<WirePacket> inputs,
            CancellationToken token
        )
        {
            var decoded = PacketCodec.Decode<string>(inputs[0].Packet);
            var encoded = PacketCodec.Encode(
                typeof(string),
                new DataPacket<string>(transform(decoded.Value), decoded.Reference)
            );
            return Task.FromResult<IReadOnlyList<WirePacket>>([new(StreamNodes.Output, encoded)]);
        }
    }

    private sealed class RegistryPeer(string instance, NodeRegistry registry, IReadOnlyCollection<string> exported)
        : IExecutionPeer
    {
        private readonly HashSet<string> resources = new(StringComparer.Ordinal)
        {
            ExecutionTopology.InstanceResource(instance),
        };

        public string Endpoint => $"https://{instance}.local";

        public Task<WorkerInventory> InspectAsync(CancellationToken token) =>
            Task.FromResult(
                new WorkerInventory(
                    instance,
                    resources,
                    exported.ToHashSet(StringComparer.Ordinal),
                    new HashSet<string>(StringComparer.Ordinal)
                )
            );

        public Task<IReadOnlyList<WirePacket>> InvokeAsync(
            string instanceName,
            string operation,
            IReadOnlyList<string> requirements,
            PacketExecutionMode mode,
            JsonElement settings,
            IReadOnlyList<WirePacket> inputs,
            CancellationToken token
        ) => registry.InvokePacketAsync(operation, mode, resources, inputs, settings, token);
    }

    private sealed class EchoFetchHandler : HttpMessageHandler
    {
        public HttpMethod? ObservedMethod { get; private set; }
        public string? ObservedHeader { get; private set; }
        public string? ObservedBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            ObservedMethod = request.Method;
            ObservedHeader = request.Headers.TryGetValues("X-Custom-Token", out var values) ? values.Single() : null;
            ObservedBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var response = new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json"),
            };
            response.Headers.Add("X-Trace", "hit");
            return response;
        }
    }
}
