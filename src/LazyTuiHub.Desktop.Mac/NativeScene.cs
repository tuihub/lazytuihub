using LazyTuiHub.Sdk;
using LazyTuiHub.Ui;

namespace LazyTuiHub.Desktop.Mac;

internal sealed record NativeScene(
    string Surface,
    string Location,
    WorkspaceState? State = null,
    Uri? Browser = null,
    string? AccountAction = null,
    string HttpIdentity = PluginHttpIdentity.UserAgent
);
