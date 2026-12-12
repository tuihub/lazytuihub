using System.Text.Json;
using Grpc.Core;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Logging;
using static LazyTuiHub.Api.RpcErrors;

namespace LazyTuiHub.Api.Hosting;

public static partial class ApiErrors
{
    public static T Run<T>(Func<T> run, ILogger logger, Func<Exception, RpcException?>? translate = null)
    {
        try
        {
            return run();
        }
        catch (Exception exception)
        {
            if (Translate(exception, logger, translate) is { } rpc)
                throw rpc;
            throw;
        }
    }

    public static async Task<T> RunAsync<T>(
        Func<Task<T>> run,
        ILogger logger,
        Func<Exception, RpcException?>? translate = null
    )
    {
        try
        {
            return await run();
        }
        catch (Exception exception)
        {
            if (Translate(exception, logger, translate) is { } rpc)
                throw rpc;
            throw;
        }
    }

    public static string ParseResourceId(string? name, string collection, string reason)
    {
        if (
            !string.IsNullOrEmpty(name)
            && name.Split('/') is [var prefix, { Length: > 0 } id]
            && string.Equals(prefix, collection, StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(id)
        )
            return id;
        throw Create(StatusCode.InvalidArgument, reason, $"Expected a resource name of the form {collection}/{{id}}.");
    }

    private static RpcException? Translate(
        Exception exception,
        ILogger logger,
        Func<Exception, RpcException?>? translate
    )
    {
        if (exception is RpcException or OperationCanceledException)
            return null;
        if (translate?.Invoke(exception) is { } custom)
            return custom;
        return exception switch
        {
            AccessRequiredException => Create(StatusCode.Unauthenticated, "SESSION_REQUIRED", exception.Message),
            AccessDeniedException => Create(StatusCode.PermissionDenied, "ACCESS_DENIED", exception.Message),
            KeyNotFoundException => Create(
                StatusCode.NotFound,
                "RESOURCE_NOT_FOUND",
                "The requested resource does not exist."
            ),
            WorkflowUnavailableException => Create(
                StatusCode.FailedPrecondition,
                "WORKFLOW_UNAVAILABLE",
                exception.Message
            ),
            ArgumentException or FormatException or JsonException => Create(
                StatusCode.InvalidArgument,
                "INVALID_ARGUMENT",
                exception.Message
            ),
            InvalidOperationException => Create(
                StatusCode.FailedPrecondition,
                "FAILED_PRECONDITION",
                exception.Message
            ),
            InstanceUnavailableException => Create(StatusCode.Unavailable, "NO_AVAILABLE_INSTANCE", exception.Message),
            PipelineExecutionException pipeline => TranslatePipeline(pipeline, logger, translate),
            _ => null,
        };
    }

    private static RpcException TranslatePipeline(
        PipelineExecutionException exception,
        ILogger logger,
        Func<Exception, RpcException?>? translate
    )
    {
        if (exception.InnerException is { } cause && translate?.Invoke(cause) is { } known)
            return known;
        if (exception.InnerException is not KeyNotFoundException)
            LogPipelineFailure(logger, exception.NodeId, exception);
        return exception.InnerException switch
        {
            PacketRejectedException rejected => Create(
                StatusCode.FailedPrecondition,
                "PACKET_REJECTED",
                rejected.Message
            ),
            UnconfirmedExecutionException unconfirmed => Create(
                StatusCode.Unknown,
                "OUTCOME_UNKNOWN",
                unconfirmed.Message
            ),
            InstanceUnavailableException unavailable => Create(
                StatusCode.Unavailable,
                "NO_AVAILABLE_INSTANCE",
                unavailable.Message
            ),
            KeyNotFoundException => Create(
                StatusCode.NotFound,
                "RESOURCE_NOT_FOUND",
                "The requested resource does not exist."
            ),
            AccessRequiredException required => Create(
                StatusCode.Unauthenticated,
                "SESSION_REQUIRED",
                required.Message
            ),
            AccessDeniedException denied => Create(StatusCode.PermissionDenied, "ACCESS_DENIED", denied.Message),
            _ => Create(
                StatusCode.Unavailable,
                "PIPELINE_FAILED",
                "The pipeline failed. Check the server log before retrying."
            ),
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pipeline failed at {NodeId}.")]
    private static partial void LogPipelineFailure(ILogger logger, string nodeId, Exception exception);
}
