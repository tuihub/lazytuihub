using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LazyTuiHub.Web.Events;

internal sealed class WebEventBroadcaster : IWebEventBroadcaster
{
    private const int ChannelCapacity = 256;
    private const int KeepaliveSeconds = 25;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly ReadOnlyMemory<byte> ConnectedFrame = Encoding.UTF8.GetBytes(": connected\n\n");
    private static readonly ReadOnlyMemory<byte> KeepaliveFrame = Encoding.UTF8.GetBytes(": keepalive\n\n");
    private readonly ConcurrentDictionary<Guid, Channel<WebEvent>> subscribers = new();

    public void Publish(string pluginId, string type, object? payload = null)
    {
        var envelope = new WebEvent(pluginId, type, payload, DateTimeOffset.UtcNow);
        foreach (var channel in subscribers.Values)
            channel.Writer.TryWrite(envelope);
    }

    public static void Map(IEndpointRouteBuilder api) => api.MapGet("/v1/events", StreamEventsAsync);

    private static async Task StreamEventsAsync(HttpContext context, WebEventBroadcaster broadcaster)
    {
        var token = context.RequestAborted;
        context.Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache, no-store";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<WebEvent>(
            new BoundedChannelOptions(ChannelCapacity) { FullMode = BoundedChannelFullMode.DropOldest }
        );
        broadcaster.subscribers[id] = channel;
        try
        {
            await context.Response.Body.WriteAsync(ConnectedFrame, token);
            await context.Response.Body.FlushAsync(token);
            await PumpEventsAsync(context, channel.Reader, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Normal client disconnect.
        }
        finally
        {
            broadcaster.subscribers.TryRemove(id, out _);
            channel.Writer.TryComplete();
        }
    }

    private static async Task PumpEventsAsync(
        HttpContext context,
        ChannelReader<WebEvent> reader,
        CancellationToken token
    )
    {
        while (!token.IsCancellationRequested)
        {
            using var keepalive = CancellationTokenSource.CreateLinkedTokenSource(token);
            keepalive.CancelAfter(TimeSpan.FromSeconds(KeepaliveSeconds));
            bool hasItem;
            try
            {
                hasItem = await reader.WaitToReadAsync(keepalive.Token);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                await context.Response.Body.WriteAsync(KeepaliveFrame, token);
                await context.Response.Body.FlushAsync(token);
                continue;
            }
            if (!hasItem)
                break;
            while (reader.TryRead(out var item))
            {
                var line = "event: message\ndata: " + JsonSerializer.Serialize(item, JsonOptions) + "\n\n";
                await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(line), token);
            }
            await context.Response.Body.FlushAsync(token);
        }
    }
}
