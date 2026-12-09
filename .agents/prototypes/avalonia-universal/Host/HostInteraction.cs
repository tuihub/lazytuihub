using Avalonia.Input;
using Avalonia.Interactivity;

namespace AvaloniaUniversal.Host;

internal static class HostInteraction
{
    internal static string ActualName { get; } =
        OperatingSystem.IsMacOS() ? "macos"
        : OperatingSystem.IsWindows() ? "windows"
        : OperatingSystem.IsLinux() ? "linux"
        : "other";
    internal static string Name { get; private set; } = ActualName;
    internal static bool IsSimulated { get; private set; }
    internal static bool UsesMacCancelAlias => Name == "macos";

    internal static void Configure(string? host)
    {
        Name = host switch
        {
            null => ActualName,
            "macos" or "windows" or "linux" => host,
            _ => throw new ArgumentException("Choose macos, windows or linux for --host.", nameof(host)),
        };
        IsSimulated = host is not null;
    }

    internal static IDisposable RegisterCancel(InputElement root, Action cancel) =>
        new CancelRegistration(root, cancel);

    private sealed class CancelRegistration : IDisposable
    {
        private readonly InputElement root;
        private readonly Action cancel;

        internal CancelRegistration(InputElement root, Action cancel)
        {
            this.root = root;
            this.cancel = cancel;
            root.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        }

        public void Dispose() => root.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);

        private void OnKeyDown(object? sender, KeyEventArgs args)
        {
            if (UsesMacCancelAlias && args.Key == Key.OemPeriod && args.KeyModifiers == KeyModifiers.Meta)
            {
                args.Handled = true;
                cancel();
            }
        }
    }
}
