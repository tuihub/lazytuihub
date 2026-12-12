using System.Text.Json;
using LazyTuiHub.Interaction;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class CapabilityEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/web/capabilities", List);
        app.MapPost("/api/web/capabilities/{group}/{action}", ExecuteAsync);
    }

    private static IResult List(CapabilityCatalog catalog) =>
        WebApiHelpers.Run(() =>
        {
            var groups = catalog
                .Groups.Select(group => new
                {
                    name = group.Name,
                    actions = group.Actions.Select(DescribeAction).ToArray(),
                })
                .ToArray();
            return WebApiHelpers.Json(new { groups });
        });

    private static Task<IResult> ExecuteAsync(
        string group,
        string action,
        HttpRequest request,
        CapabilityCatalog catalog,
        IWebEventBroadcaster broadcaster,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            var capability = catalog.Get(group).Get(action);
            var payload = await ReadExecutionBodyAsync(request, token);
            var arguments = payload?.Arguments ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            var secrets = payload?.Secrets ?? new Dictionary<string, string>(StringComparer.Ordinal);
            var outputs = new List<object>();
            var notifications = new List<string>();
            var output = new InteractionOutput(outputs.Add, notifications.Add);

            string? ReadArgument(string name)
            {
                if (!arguments.TryGetValue(name, out var element))
                    return null;
                return element.ValueKind switch
                {
                    JsonValueKind.Null or JsonValueKind.Undefined => null,
                    JsonValueKind.String => element.GetString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => element.GetRawText(),
                };
            }

            string ReadSecret(string name)
            {
                if (secrets.TryGetValue(name, out var value))
                    return value;
                return ReadArgument(name) ?? string.Empty;
            }

            var value = await capability.InvokeAsync(ReadArgument, ReadSecret, output, token);
            var ok = value is not UnsuccessfulResult;
            var result = value is UnsuccessfulResult unsuccessful ? unsuccessful.Detail : value;
            broadcaster.Publish(
                "host",
                "capabilities.executed",
                new
                {
                    group,
                    action,
                    ok,
                }
            );
            return WebApiHelpers.Json(
                new
                {
                    ok,
                    result,
                    outputs,
                    notifications,
                }
            );
        });

    private static async Task<ExecuteRequest?> ReadExecutionBodyAsync(HttpRequest request, CancellationToken token)
    {
        if (request.ContentLength is 0)
            return null;
        using var reader = new StreamReader(request.Body, leaveOpen: true);
        var text = await reader.ReadToEndAsync(token);
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return JsonSerializer.Deserialize<ExecuteRequest>(text, WebApiHelpers.JsonOptions);
    }

    private static object DescribeAction(Capability capability) =>
        new
        {
            name = capability.Name,
            description = capability.Description,
            dataLossNotice = capability.DataLossNotice,
            parameters = capability.Parameters.Where(p => p.IsInput).Select(DescribeParameter).ToArray(),
        };

    private static object DescribeParameter(CapabilityParameter parameter)
    {
        var underlying = Nullable.GetUnderlyingType(parameter.ValueType) ?? parameter.ValueType;
        var kind = ClassifyParameter(parameter, underlying);
        var defaultValue = parameter.DefaultValue is Enum enumValue ? enumValue.ToString() : parameter.DefaultValue;
        var choices = underlying.IsEnum ? Enum.GetNames(underlying) : null;
        return new
        {
            name = parameter.Name,
            kind,
            optional = parameter.Optional,
            defaultValue,
            choices,
            valueType = underlying.Name,
        };
    }

    private static string ClassifyParameter(CapabilityParameter parameter, Type underlying)
    {
        if (parameter.IsSecret)
            return "secret";
        if (underlying == typeof(bool))
            return "boolean";
        if (underlying.IsEnum)
            return "enum";
        if (IsNumericType(underlying))
            return "number";
        return "text";
    }

    private static bool IsNumericType(Type type) =>
        type == typeof(byte)
        || type == typeof(sbyte)
        || type == typeof(short)
        || type == typeof(ushort)
        || type == typeof(int)
        || type == typeof(uint)
        || type == typeof(long)
        || type == typeof(ulong)
        || type == typeof(float)
        || type == typeof(double)
        || type == typeof(decimal);

    private sealed record ExecuteRequest(
        Dictionary<string, JsonElement>? Arguments = null,
        Dictionary<string, string>? Secrets = null
    );
}
