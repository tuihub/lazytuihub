namespace LazyTuiHub.Web.Access;

public sealed record IssuedGrantRecord(string Username, string Uri, bool CanRead, bool CanWrite);
