using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed record WorkspaceState
{
    public IReadOnlyList<WorkspaceLink> Destinations { get; init; } = [];
    public string? Page { get; init; }
    public string Connection { get; init; } = "connected";
    public string Search { get; init; } = "";
    public IReadOnlyDictionary<string, string> Choices { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
    public UiPageContent Content { get; init; } = new([], "");
    public IReadOnlyList<string> Selection { get; init; } = [];
    public UiDetail? Detail { get; init; }
    public string? ResultText { get; init; }
    public WorkspaceForm? Form { get; init; }
    public string Notice { get; init; } = "";
    public string FormError { get; init; } = "";
    public bool? RetryAppend { get; init; }
    public bool Loading { get; init; }
    public bool Applying { get; init; }
    public bool Submitting { get; init; }
    public long ReturnToList { get; init; }
}
