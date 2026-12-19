---
title: "Step 4: OpenRouter Summarization & Daily Schedule"
description: Store the OpenRouter API key safely, wire a 3-stage collect-summarize-store workflow with failover, and schedule automatic daily runs.
---

In Step 3 we collected today's events and articles into a `JournalDraft`. Now let's turn those raw bullets into a readable summary via OpenRouter (with a deterministic local fallback when no API key is configured) and run generation automatically every day.

## Configure the API Key and Isolated HTTP Client

First, add a capability to `DailyJournalOperations` that accepts `SecretInput` (masked in CLI prompts and rendered as a password input in the Web Developer Mode inspector). Read it with `apiKey.Read()` and persist it into node-local `PluginKv` from Step 2:

```csharp
[Capability("Configure the node-local OpenRouter API key and optional model")]
public object ConfigureOpenRouter(SecretInput apiKey, string? model = null)
{
    var settings = store.ConfigureOpenRouter(apiKey.Read(), model);
    return new
    {
        configured = !string.IsNullOrWhiteSpace(settings.ApiKey),
        model = settings.Model,
        baseUrl = settings.BaseUrl,
    };
}
```

Because plugins share one DI container, register outbound HTTP handlers keyed by `PluginProject.Id` so plugins never clobber each other's proxy or redirect settings, then inject it in `OpenRouterSummarizer`:

```csharp
// DailyJournalPlugin.Configure
var worker = registration.Configuration.GetValue<bool>("worker");
registration.Services.AddKeyedSingleton<HttpMessageHandler>(
    PluginProject.Id,
    (_, _) => new HttpClientHandler
    {
        AllowAutoRedirect = false,
        CheckCertificateRevocationList = worker,
        UseProxy = !worker,
    }
);
```

Inside `OpenRouterSummarizer.SummarizeAsync`, fall back cleanly to a local template (`UsedLlm: false`) when no API key is configured in `PluginKv` or `OPENROUTER_API_KEY`; otherwise send `POST {settings.BaseUrl}/chat/completions`:

```csharp
public async Task<SummarizedJournalDraft> SummarizeAsync(JournalDraft draft, CancellationToken cancellationToken)
{
    var settings = store.ResolveOpenRouterSettings();
    var title = $"Daily Journal — {draft.Date}";
    if (string.IsNullOrWhiteSpace(settings.ApiKey))
    {
        return new(
            draft.Date,
            draft.Space,
            title,
            BuildDeterministicSummary(draft),
            "fallback/template",
            UsedLlm: false,
            draft.Activities
        );
    }

    var summary = await RequestCompletionAsync(draft, settings, cancellationToken);
    return new(draft.Date, draft.Space, title, summary, settings.Model, UsedLlm: true, draft.Activities);
}
```

## Split Collection, LLM Call, and Storage into a Workflow

Why split `CollectAsync`, `SummarizeAsync`, and `Save` into workflow nodes instead of calling them directly in one method?

Think about a typical self-hosted setup: your primary workspace lives on a local NAS, while another worker node has outbound access to OpenRouter. Modeling the three stages as a workflow lets the host route work across nodes automatically without custom RPC code:

- **`daily-journal.collect`** and **`daily-journal.store`** read and write the workspace SQLite database, so they use `RegisterOwned` pinned to `ExecutionTopology.PrimaryWorkspace` (always runs on the primary host without blind retries).
- **`daily-journal.summarize`** is stateless network I/O, so it uses `RegisterRepeatable`; it runs locally first and automatically fails over to another worker if the local host hits a transient outage.

```csharp
private static void RegisterNodes(NodeRegistration nodes, IServiceProvider services)
{
    var collector = services.GetRequiredService<DailyJournalCollector>();
    var summarizer = services.GetRequiredService<OpenRouterSummarizer>();
    var store = services.GetRequiredService<DailyJournalStore>();

    nodes.RegisterOwned<string, JournalDraft>(
        new(
            "daily-journal.collect",
            "daily-journal",
            [PortDescriptor.Stream<string>(StreamNodes.Input)],
            [PortDescriptor.Stream<JournalDraft>(StreamNodes.Output)],
            ExecutionTopology.PrimaryWorkspace,
            new(PluginProject.Id, DailyJournalStore.EntriesCollection, AccessMode.Read)
        ),
        async (packet, _, token) =>
        {
            var draft = await collector.CollectAsync(packet.Value, token);
            return new DataPacket<JournalDraft>(
                draft,
                new DataReference("daily-journal.entry", draft.Date, draft.Space)
            );
        }
    );

    nodes.RegisterRepeatable<JournalDraft, SummarizedJournalDraft>(
        new(
            "daily-journal.summarize",
            "daily-journal",
            [PortDescriptor.Stream<JournalDraft>(StreamNodes.Input)],
            [PortDescriptor.Stream<SummarizedJournalDraft>(StreamNodes.Output)]
        ),
        (draft, _, token) => summarizer.SummarizeAsync(draft, token)
    );

    nodes.RegisterOwned<SummarizedJournalDraft, JournalEntry>(
        new(
            "daily-journal.store",
            "daily-journal",
            [PortDescriptor.Stream<SummarizedJournalDraft>(StreamNodes.Input)],
            [PortDescriptor.Stream<JournalEntry>(StreamNodes.Output)],
            ExecutionTopology.PrimaryWorkspace,
            new(PluginProject.Id, DailyJournalStore.EntriesCollection, AccessMode.Write)
        ),
        (packet, _, _) =>
        {
            var entry = store.Save(packet.Value);
            collector.TrySyncCalendarMilestone(entry);
            var reference = new DataReference("daily-journal.entry", entry.Date, packet.Value.Space);
            return Task.FromResult(new DataPacket<JournalEntry>(entry, reference));
        }
    );
}
```

Keep two safety habits in repeatable nodes:

1. **Keep secrets out of wire packets**: `JournalDraft` carries only date, space, and activities—never `ApiKey`. Each node resolves credentials locally from its own `PluginKv` or configuration.
2. **Distinguish transient failures from rejections**: throw `InstanceUnavailableException` on timeouts, `429`, or `5xx` (eligible for worker failover), and `PacketRejectedException` on `400`, `401`, or malformed JSON (stop immediately instead of retrying across workers).

```csharp
private static void EnsureSuccessResponse(HttpStatusCode statusCode, string body)
{
    if (statusCode is >= HttpStatusCode.OK and < HttpStatusCode.Ambiguous)
        return;
    var code = (int)statusCode;
    if (statusCode == HttpStatusCode.TooManyRequests || code >= 500)
        throw new InstanceUnavailableException($"OpenRouter returned transient HTTP {code}.");
    throw new PacketRejectedException(
        $"OpenRouter rejected the completion request with HTTP {code}.",
        new HttpRequestException(string.IsNullOrWhiteSpace(body) ? $"HTTP {code}" : body)
    );
}
```

## Chain and Trigger the Workflow

Chain the three nodes in `Configure` with `StreamWorkflow.Chain`, and run the pipeline via `workflows.CollectAsync<JournalEntry>` inside `DailyJournalGenerator`. Wire both `POST /entries/{date}:generate` and the `[Capability]` `Generate` method to the same generator:

```csharp
// DailyJournalPlugin.Configure
registration.DataTypes.Add("daily-journal.entry");
registration.RegisterNodes = RegisterNodes;
registration.Workflows.Add(
    StreamWorkflow.Chain(
        GenerateWorkflow,
        [
            PipelineNode.Create("collect", "daily-journal.collect"),
            PipelineNode.Create("summarize", "daily-journal.summarize"),
            PipelineNode.Create("store", "daily-journal.store"),
        ],
        boundaryInput: true,
        boundaryOutput: true
    )
);
```

```csharp
internal sealed class DailyJournalGenerator(IWorkflowExecutor workflows, IWebEventBroadcaster? broadcaster)
{
    public async Task<JournalEntry> GenerateAsync(string? date, CancellationToken cancellationToken)
    {
        var dateKey = DailyJournalDates.ParseOrToday(date);
        var entries = await workflows.CollectAsync<JournalEntry>(
            DailyJournalPlugin.GenerateWorkflow,
            dateKey,
            cancellationToken
        );
        var entry = entries[^1];
        broadcaster?.Publish(PluginProject.Id, "journal.updated", new { date = entry.Date, usedLlm = entry.UsedLlm });
        return entry;
    }
}
```

Running `configure-open-router` and `generate` in the CLI—or calling `POST /api/plugins/lazytuihub.plugin.examples.daily-journal/entries/2026-12-19:generate`—now executes the full collect -> summarize -> store + Calendar milestone pipeline end to end.

## Schedule Automatic Daily Runs

To generate a journal automatically each day, register a `PluginTask` in `Configure`. Declaring `[GenerateWorkflow]` lets the host verify pipeline availability before startup and cancel the loop cleanly via `stoppingToken` on shutdown or plugin disable:

```csharp
registration.Tasks.Add(new("daily-journal.auto", [GenerateWorkflow], RunScheduledLoopAsync));

private static async Task RunScheduledLoopAsync(IServiceProvider services, CancellationToken stoppingToken)
{
    var options = services.GetRequiredService<DailyJournalOptions>();
    var generator = services.GetRequiredService<DailyJournalGenerator>();
    using var timer = new PeriodicTimer(options.ScheduleInterval);
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
        try
        {
            await generator.GenerateAsync(DailyJournalDates.TodayUtc(), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            LogScheduledGenerationFailed(logger, error);
        }
    }
}
```

## Next Step

The backend is now complete across CLI, HTTP, and background scheduling. Finish the tutorial in [Step 5: Adding a Web Page & Global Search](./web-ui.md) to give `DailyJournal` a sidebar UI and wire up `Cmd/Ctrl+K` search.
