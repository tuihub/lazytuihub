using LazyTuiHub.Framework;

namespace LazyTuiHub.Sdk;

public sealed record DeclaredPage(
    string Id,
    string Title,
    string? Icon = null,
    AccountResourceAccess? RequiredReadResource = null,
    int Order = 0,
    IReadOnlyDictionary<string, string>? LocalizedTitles = null
);
