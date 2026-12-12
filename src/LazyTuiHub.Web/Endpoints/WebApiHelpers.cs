using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class WebApiHelpers
{
    public static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public static IResult Json(object value, int statusCode = StatusCodes.Status200OK) =>
        Results.Json(value, JsonOptions, statusCode: statusCode);

    public static IResult BadRequest(string message) => Json(new { error = message }, StatusCodes.Status400BadRequest);

    public static void RequireOperationsWrite(ResourceAccess access)
    {
        if (!access.Allows(ResourceUri.SystemControl("operations"), AccessMode.Write))
            throw new AccessDeniedException();
    }

    public static async Task<T> ReadBodyAsync<T>(HttpRequest request, CancellationToken token)
    {
        var value = await JsonSerializer.DeserializeAsync<T>(request.Body, JsonOptions, token);
        return value ?? throw new ArgumentException("Request body is required.", nameof(request));
    }

    public static async Task<IResult> RunAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return MapError(error);
        }
    }

    public static IResult Run(Func<IResult> action)
    {
        try
        {
            return action();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return MapError(error);
        }
    }

    private static IResult MapError(Exception error) =>
        error switch
        {
            AccessRequiredException => Json(
                new { error = "Authentication is required." },
                StatusCodes.Status401Unauthorized
            ),
            AccessDeniedException => Json(new { error = "Access denied." }, StatusCodes.Status403Forbidden),
            KeyNotFoundException => Json(new { error = error.Message }, StatusCodes.Status404NotFound),
            ArgumentException or FormatException or JsonException => Json(
                new { error = error.Message },
                StatusCodes.Status400BadRequest
            ),
            WorkflowUnavailableException => Json(new { error = error.Message }, StatusCodes.Status409Conflict),
            InstanceUnavailableException => Json(
                new { error = error.Message },
                StatusCodes.Status503ServiceUnavailable
            ),
            InvalidOperationException => Json(new { error = error.Message }, StatusCodes.Status409Conflict),
            PipelineExecutionException => Json(
                new { error = error.GetBaseException().Message },
                StatusCodes.Status500InternalServerError
            ),
            _ => Json(new { error = error.GetBaseException().Message }, StatusCodes.Status500InternalServerError),
        };
}
