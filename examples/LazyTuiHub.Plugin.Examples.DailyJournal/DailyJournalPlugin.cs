using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed partial class DailyJournalPlugin : IApplicationPlugin
{
    public const string GenerateWorkflow = "daily-journal.generate";

    private const string ModuleName = "daily-journal";
    private const string PageId = "journal";
    private const string CollectNodeType = "daily-journal.collect";
    private const string SummarizeNodeType = "daily-journal.summarize";
    private const string StoreNodeType = "daily-journal.store";
    private const string DefaultModel = "openai/gpt-4o-mini";
    private const int DefaultScheduleHours = 24;
    private const int PageOrder = 45;

    private static readonly Uri DefaultBaseUri = new("https://openrouter.ai/api/v1");

    public void Configure(PluginRegistration registration)
    {
        var options = ReadOptions(registration);
        var worker = registration.Configuration.GetValue<bool>("worker");
        var hasCalendarPeer = registration.HasPeer(PluginProject.Calendar);
        var hasArticlesPeer = registration.HasPeer(PluginProject.Articles);

        registration.Migrations.Add(DailyJournalStore.InitialMigration(registration.Storage.Db));
        registration.Retentions.Add(DailyJournalStore.LogsCollection);

        registration.Services.AddSingleton(options);
        registration.Services.AddKeyedSingleton<HttpMessageHandler>(PluginProject.Id, (_, _) => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CheckCertificateRevocationList = worker,
                UseProxy = !worker,
            });
        registration.Services.AddSingleton(_ => new DailyJournalStore(
            registration.Storage,
            registration.Configuration,
            options,
            registration.PluginDataDirectory
        ));
        registration.Services.AddSingleton(services => new DailyJournalCollector(
            services,
            registration.Storage.Db,
            hasCalendarPeer,
            hasArticlesPeer
        ));
        registration.Services.AddSingleton<OpenRouterSummarizer>();
        registration.Services.AddSingleton<DailyJournalGenerator>();

        registration.DataTypes.Add("daily-journal.entry");
        registration.RegisterNodes = RegisterNodes;
        registration.Workflows.Add(
            StreamWorkflow.Chain(
                GenerateWorkflow,
                [
                    PipelineNode.Create("collect", CollectNodeType),
                    PipelineNode.Create("summarize", SummarizeNodeType),
                    PipelineNode.Create("store", StoreNodeType),
                ],
                boundaryInput: true,
                boundaryOutput: true
            )
        );
        registration.Tasks.Add(new("daily-journal.auto", [GenerateWorkflow], RunScheduledLoopAsync));
        registration.Hooks = new(
            Cleanup: (services, _) =>
            {
                services.GetRequiredService<DailyJournalStore>().PurgeExports();
                return Task.CompletedTask;
            },
            Uninstall: (services, _) =>
            {
                services.GetRequiredService<DailyJournalStore>().DeleteDataDirectory();
                return Task.CompletedTask;
            }
        );

        registration.Pages.Add(
            new(
                PageId,
                "Daily Journal",
                "book",
                new(PluginProject.Id, DailyJournalStore.EntriesCollection, AccessMode.Read),
                Order: PageOrder,
                LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "每日总结" }
            )
        );
        var pluginKey = ResourceUri.PluginKey(PluginProject.Id);
        registration.ResourceLinks.Add(new(pluginKey, "entries/{date}", PageId, "/entries/{date}"));
        registration.ResourceLinks.Add(new(pluginKey, "entries", PageId, ""));

        registration.Search = (services, query, _) =>
            ValueTask.FromResult(
                services.GetRequiredService<DailyJournalStore>().SearchWorkspaceHits(query.Text, query.Limit)
            );
        registration.AddCapabilities<DailyJournalOperations>(ModuleName);
        registration.MapEndpoints = MapEndpoints;
    }

    private static void RegisterNodes(NodeRegistration nodes, IServiceProvider services)
    {
        var collector = services.GetRequiredService<DailyJournalCollector>();
        var summarizer = services.GetRequiredService<OpenRouterSummarizer>();
        var store = services.GetRequiredService<DailyJournalStore>();

        nodes.RegisterOwned<string, JournalDraft>(
            new(
                CollectNodeType,
                ModuleName,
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
                SummarizeNodeType,
                ModuleName,
                [PortDescriptor.Stream<JournalDraft>(StreamNodes.Input)],
                [PortDescriptor.Stream<SummarizedJournalDraft>(StreamNodes.Output)]
            ),
            (draft, _, token) => summarizer.SummarizeAsync(draft, token)
        );

        nodes.RegisterOwned<SummarizedJournalDraft, JournalEntry>(
            new(
                StoreNodeType,
                ModuleName,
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

    private static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/entries", (DailyJournalStore store) => Results.Ok(new { entries = store.ListVisible() }));

        endpoints.MapGet("/entries/{date}", (string date, DailyJournalStore store) =>
        {
            if (!TryNormalizeDate(date, out var normalized, out var error))
                return Results.BadRequest(new { error });
            var entry = store.GetVisible(normalized);
            return entry is null ? Results.NotFound() : Results.Ok(entry);
        });

        endpoints.MapPost(
            "/entries/{date}:generate",
            async (string date, DailyJournalGenerator generator, CancellationToken cancellationToken) =>
            {
                if (!TryNormalizeDate(date, out var normalized, out var error))
                    return Results.BadRequest(new { error });
                try
                {
                    var entry = await generator.GenerateAsync(normalized, cancellationToken);
                    return Results.Ok(entry);
                }
                catch (PipelineExecutionException ex)
                {
                    return MapPipelineError(ex);
                }
            }
        );
    }

    private static IResult MapPipelineError(PipelineExecutionException exception)
    {
        var inner = exception.InnerException;
        if (inner is AccessDeniedException or AccessRequiredException)
            ExceptionDispatchInfo.Capture(inner).Throw();
        if (inner is PacketRejectedException rejected)
            return Results.BadRequest(new { error = rejected.Message });
        if (inner is InstanceUnavailableException unavailable)
            return Results.Json(
                new { error = unavailable.Message },
                statusCode: StatusCodes.Status503ServiceUnavailable
            );
        ExceptionDispatchInfo.Capture(exception).Throw();
        return Results.StatusCode(StatusCodes.Status500InternalServerError);
    }

    private static async Task RunScheduledLoopAsync(IServiceProvider services, CancellationToken stoppingToken)
    {
        var options = services.GetRequiredService<DailyJournalOptions>();
        var generator = services.GetRequiredService<DailyJournalGenerator>();
        var logger = services.GetRequiredService<ILogger<DailyJournalPlugin>>();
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

    private static DailyJournalOptions ReadOptions(PluginRegistration registration)
    {
        var baseUrl = ReadSetting(registration.Settings, "baseUrl") ?? DefaultBaseUri.AbsoluteUri;
        var model = ReadSetting(registration.Settings, "model") ?? DefaultModel;
        var intervalText = ReadSetting(registration.Settings, "scheduleInterval");
        var interval =
            intervalText is not null
            && TimeSpan.TryParse(intervalText, CultureInfo.InvariantCulture, out var parsed)
            && parsed > TimeSpan.Zero
                ? parsed
                : TimeSpan.FromHours(DefaultScheduleHours);
        return new(baseUrl.TrimEnd('/'), model, interval);
    }

    private static string? ReadSetting(JsonElement settings, string propertyName) =>
        settings.ValueKind == JsonValueKind.Object
        && settings.TryGetProperty(propertyName, out var value)
        && value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;

    private static bool TryNormalizeDate(string input, out string normalized, out string error)
    {
        try
        {
            normalized = DailyJournalDates.ParseOrToday(input);
            error = string.Empty;
            return true;
        }
        catch (ArgumentException ex)
        {
            normalized = string.Empty;
            error = ex.Message;
            return false;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Scheduled daily journal generation failed; will retry on the next interval."
    )]
    private static partial void LogScheduledGenerationFailed(ILogger logger, Exception exception);
}
