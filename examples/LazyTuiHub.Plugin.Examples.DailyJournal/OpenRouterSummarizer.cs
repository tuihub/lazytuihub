using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LazyTuiHub.Framework;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class OpenRouterSummarizer : IDisposable
{
    private const string UserAgentHeader = "LazyTuiHub-DailyJournal/1.0";
    private const string RefererHeader = "HTTP-Referer";
    private const string TitleHeader = "X-Title";
    private const string FallbackModel = "fallback/template";
    private const string ChatCompletionsPath = "/chat/completions";
    private const int RequestTimeoutSeconds = 30;
    private const int ServerErrorStatus = 500;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly DailyJournalStore store;
    private readonly HttpClient client;

    public OpenRouterSummarizer(
        DailyJournalStore store,
        [FromKeyedServices(PluginProject.Id)] HttpMessageHandler transport
    )
    {
        this.store = store;
        client = new HttpClient(transport, disposeHandler: false)
        {
            Timeout = TimeSpan.FromSeconds(RequestTimeoutSeconds),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgentHeader);
    }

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
                FallbackModel,
                UsedLlm: false,
                draft.Activities
            );
        }

        var summary = await RequestCompletionAsync(draft, settings, cancellationToken);
        return new(draft.Date, draft.Space, title, summary, settings.Model, UsedLlm: true, draft.Activities);
    }

    public void Dispose() => client.Dispose();

    private async Task<string> RequestCompletionAsync(
        JournalDraft draft,
        OpenRouterSettings settings,
        CancellationToken cancellationToken
    )
    {
        using var request = CreateRequest(draft, settings);
        using var response = await SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureSuccessResponse(response.StatusCode, body);
        return ExtractCompletionText(body);
    }

    private static HttpRequestMessage CreateRequest(JournalDraft draft, OpenRouterSettings settings)
    {
        var payload = new
        {
            model = settings.Model,
            messages = new[]
            {
                new
                {
                    role = "system",
                    content = "Summarize the user's daily workspace activity into a concise, warm journal note.",
                },
                new { role = "user", content = BuildPrompt(draft) },
            },
        };
        var request = new HttpRequestMessage(HttpMethod.Post, settings.BaseUrl + ChatCompletionsPath)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload, JsonOptions),
                Encoding.UTF8,
                "application/json"
            ),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        request.Headers.TryAddWithoutValidation(RefererHeader, "https://github.com/tuihub/lazytuihub");
        request.Headers.TryAddWithoutValidation(TitleHeader, "LazyTuiHub Daily Journal");
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException error)
        {
            throw new InstanceUnavailableException("OpenRouter endpoint is temporarily unreachable.", error);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InstanceUnavailableException("OpenRouter request timed out.", error);
        }
    }

    private static void EnsureSuccessResponse(HttpStatusCode statusCode, string body)
    {
        if (statusCode is >= HttpStatusCode.OK and < HttpStatusCode.Ambiguous)
            return;
        var code = (int)statusCode;
        if (statusCode == HttpStatusCode.TooManyRequests || code >= ServerErrorStatus)
            throw new InstanceUnavailableException($"OpenRouter returned transient HTTP {code}.");
        throw new PacketRejectedException(
            $"OpenRouter rejected the completion request with HTTP {code}.",
            new HttpRequestException(string.IsNullOrWhiteSpace(body) ? $"HTTP {code}" : body)
        );
    }

    private static string ExtractCompletionText(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (
                document.RootElement.TryGetProperty("choices", out var choices)
                && choices.ValueKind == JsonValueKind.Array
                && choices.GetArrayLength() > 0
                && choices[0].TryGetProperty("message", out var message)
                && message.TryGetProperty("content", out var content)
                && content.ValueKind == JsonValueKind.String
            )
            {
                var text = content.GetString()?.Trim();
                if (!string.IsNullOrEmpty(text))
                    return text;
            }
            throw new PacketRejectedException(
                "OpenRouter returned an empty completion.",
                new InvalidOperationException("Missing choices[0].message.content.")
            );
        }
        catch (JsonException error)
        {
            throw new PacketRejectedException("OpenRouter returned malformed JSON.", error);
        }
    }

    private static string BuildPrompt(JournalDraft draft)
    {
        var prompt = new StringBuilder();
        prompt.Append("Date: ").AppendLine(draft.Date);
        if (draft.Activities.Count == 0)
        {
            prompt.AppendLine("No calendar or article activities were recorded.");
            return prompt.ToString();
        }
        prompt.AppendLine("Activities:");
        foreach (var item in draft.Activities)
        {
            prompt.Append("- [").Append(item.Source).Append("] ").Append(item.Title);
            if (!string.IsNullOrWhiteSpace(item.Detail))
                prompt.Append(" — ").Append(item.Detail);
            prompt.AppendLine();
        }
        return prompt.ToString();
    }

    private static string BuildDeterministicSummary(JournalDraft draft)
    {
        if (draft.Activities.Count == 0)
            return $"Quiet day on {draft.Date}: no calendar events or articles were recorded.";

        var grouped = draft
            .Activities.GroupBy(item => item.Source, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Count()} {group.Key}");
        var builder = new StringBuilder();
        builder
            .Append("Recorded ")
            .Append(draft.Activities.Count)
            .Append(" activities on ")
            .Append(draft.Date)
            .Append(" (")
            .Append(string.Join(", ", grouped))
            .AppendLine("):");
        foreach (var item in draft.Activities)
            builder.Append("- [").Append(item.Source).Append("] ").AppendLine(item.Title);
        return builder.ToString().TrimEnd();
    }
}
