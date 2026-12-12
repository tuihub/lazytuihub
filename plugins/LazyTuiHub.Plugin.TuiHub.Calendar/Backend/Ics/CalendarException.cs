using Grpc.Core;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public sealed class CalendarException(
    StatusCode statusCode,
    string reason,
    string message,
    Exception? innerException = null
) : Exception(message, innerException)
{
    public StatusCode StatusCode { get; } = statusCode;
    public string Reason { get; } = reason;

    public static CalendarException InvalidArgument(string reason, string message, Exception? inner = null) =>
        new(StatusCode.InvalidArgument, reason, message, inner);

    public static CalendarException NotFound(string reason, string message) =>
        new(StatusCode.NotFound, reason, message);

    public static CalendarException AlreadyExists(string reason, string message) =>
        new(StatusCode.AlreadyExists, reason, message);

    public static CalendarException FailedPrecondition(string reason, string message) =>
        new(StatusCode.FailedPrecondition, reason, message);

    public static CalendarException Aborted(string reason, string message) => new(StatusCode.Aborted, reason, message);

    public static CalendarException Unauthenticated(string reason, string message, Exception? inner = null) =>
        new(StatusCode.Unauthenticated, reason, message, inner);

    public static CalendarException Unavailable(string reason, string message, Exception? inner = null) =>
        new(StatusCode.Unavailable, reason, message, inner);
}
