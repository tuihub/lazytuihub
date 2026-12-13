using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LazyTuiHub.Web.Events;

internal sealed class WebEventBroadcaster(ResourceAccess access) : IWebEventBroadcaster
{
    private const int ChannelCapacity = 256;
    private const int KeepaliveSeconds = 25;
    private static readonly string OperationsUri = ResourceUri.SystemControl("operations");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly ReadOnlyMemory<byte> ConnectedFrame = Encoding.UTF8.GetBytes(": connected\n\n");
    private static readonly ReadOnlyMemory<byte> KeepaliveFrame = Encoding.UTF8.GetBytes(": keepalive\n\n");
    private readonly ConcurrentDictionary<Guid, Subscriber> subscribers = new();

    public void Publish(string pluginId, string type, object? payload = null)
    {
        var envelope = new WebEvent(pluginId, type, payload, DateTimeOffset.UtcNow);
        if (access.IsSingleAccount)
        {
            foreach (var subscriber in subscribers.Values)
                subscriber.Channel.Writer.TryWrite(envelope);
            return;
        }

        if (string.Equals(pluginId, "host", StringComparison.Ordinal))
        {
            PublishHostEvent(envelope);
            return;
        }

        if (!access.TryGetCurrentPrincipal(out var actor))
            return;
        var targetAccount = actor.Account;
        foreach (
            var subscriber in subscribers.Values.Where(item =>
                ShouldDeliverPluginEvent(item.Principal, pluginId, targetAccount)
            )
        )
            subscriber.Channel.Writer.TryWrite(envelope);
    }

    private void PublishHostEvent(WebEvent envelope)
    {
        if (string.Equals(envelope.Type, "access.changed", StringComparison.Ordinal))
        {
            var sanitized = envelope with { Payload = null };
            foreach (var subscriber in subscribers.Values.Where(item => item.Principal is not null))
                subscriber.Channel.Writer.TryWrite(sanitized);
            return;
        }

        foreach (
            var subscriber in subscribers.Values.Where(item =>
                item.Principal is { } principal && principal.Allows(OperationsUri, AccessMode.Write)
            )
        )
            subscriber.Channel.Writer.TryWrite(envelope);
    }

    private static bool ShouldDeliverPluginEvent(AccessPrincipal? principal, string pluginId, string account)
    {
        if (principal is null || !string.Equals(principal.Account, account, StringComparison.Ordinal))
            return false;
        if (principal.OwnsAccount)
            return true;
        var accountScope = $"lazytuihub://{pluginId}/accounts/{account}";
        var accountPrefix = accountScope + "/";
        return principal
            .Grants()
            .Any(grant =>
                grant.Mode.HasFlag(AccessMode.Read)
                && (
                    ResourceUri.Covers(grant.Uri, accountScope)
                    || grant.Uri.StartsWith(accountPrefix, StringComparison.Ordinal)
                )
            );
    }

    public static void Map(IEndpointRouteBuilder api) => api.MapGet("/v1/events", StreamEventsAsync);

    private static async Task StreamEventsAsync(
        HttpContext context,
        WebEventBroadcaster broadcaster,
        ResourceAccess access
    )
    {
        var token = context.RequestAborted;
        context.Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache, no-store";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<WebEvent>(
            new BoundedChannelOptions(ChannelCapacity) { FullMode = BoundedChannelFullMode.DropOldest }
        );
        var principal = access.IsSingleAccount ? null : access.CurrentPrincipal;
        broadcaster.subscribers[id] = new(channel, principal);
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

    private sealed record Subscriber(Channel<WebEvent> Channel, AccessPrincipal? Principal);
}
