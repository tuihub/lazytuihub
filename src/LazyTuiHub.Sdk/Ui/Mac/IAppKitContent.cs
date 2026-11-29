using System.Runtime.Versioning;

namespace LazyTuiHub.Sdk.Ui.Mac;

/// <summary>Optional custom content in a trusted plugin workspace. Called on the AppKit main thread.</summary>
[SupportedOSPlatform("macos")]
public interface IAppKitContent
{
    /// <summary>Transfers a retained (+1) NSView to the host. Zero selects the supplied semantic content.</summary>
    nint CreateView(string slot, string item);
}
