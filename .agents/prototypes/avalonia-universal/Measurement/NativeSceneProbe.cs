using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaUniversal.Sample;

namespace AvaloniaUniversal.Measurement;

internal static class NativeSceneProbe
{
    internal static async Task RunAsync(Window window, PageModel model, Func<Window?> dialogAccessor, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var report = new Dictionary<string, object?>
        {
            ["source"] =
                "Normal UsePlatformDetect window; programmatic Avalonia controls, IInvokeProvider and routed Escape",
            ["imageSource"] = "Avalonia RenderTargetBitmap of the dialog control tree; not an OS-composited screenshot",
            ["limitations"] =
                "No OS pointer/key injection, external AX, VoiceOver, IME or system-compositor verification; no TCC changes",
            ["startedUtc"] = DateTimeOffset.UtcNow,
            ["hostOs"] = RuntimeInformation.OSDescription,
            ["processId"] = Environment.ProcessId,
            ["runtime"] = Environment.Version.ToString(),
            ["avalonia"] = typeof(Window).Assembly.GetName().Version?.ToString(),
            ["passed"] = false,
        };
        try
        {
            window.Activate();
            await DrainAsync();
            var search = Find<TextBox>(window, "SearchInput");
            var draft = Find<TextBox>(window, "ActiveTags.Input");
            var list = Find<ListBox>(window, "ItemsList");
            var delete = Find<Button>(window, "DeleteItem");
            draft.Text = "draft";
            list.SelectedIndex = 0;
            var originFocused = delete.Focus();
            await DrainAsync();
            report["before"] = State(window, model);
            report["originFocusReturned"] = originFocused;

            var peer = ControlAutomationPeer.CreatePeerForElement(delete);
            if (peer is not IInvokeProvider invoke)
                throw new InvalidOperationException("The displayed delete control has no IInvokeProvider.");
            invoke.Invoke();
            await WaitAsync(() => dialogAccessor() is { IsVisible: true } live && !ReferenceEquals(live, window));
            await DrainAsync();
            var dialog = dialogAccessor()!;
            var ownedDuringModal = ReferenceEquals(dialog.Owner, window);
            var cancel = Find<Button>(dialog, "CancelDeletion");
            var confirm = Find<Button>(dialog, "ConfirmDeletion");
            var initialCancelFocused = cancel.IsKeyboardFocusWithin;
            report["dialog"] = new
            {
                ownerMatches = ownedDuringModal,
                ownerTracksDialog = window.OwnedWindows.Contains(dialog),
                owner = WindowState(window),
                modal = WindowState(dialog),
                initialFocus = Focus(dialog),
                cancel = Describe(cancel),
                confirm = Describe(confirm),
            };
            dialog.UpdateLayout();
            using (
                var bitmap = new RenderTargetBitmap(
                    PixelSize.FromSize(dialog.ClientSize, dialog.RenderScaling),
                    new Vector(96 * dialog.RenderScaling, 96 * dialog.RenderScaling)
                )
            )
            {
                bitmap.Render(dialog);
                bitmap.Save(Path.Combine(outputDir, "dialog-control-tree.png"), new PngBitmapEncoderOptions());
            }

            var backgroundFocus = search.Focus();
            await DrainAsync();
            var backgroundFocusBlocked =
                !backgroundFocus && !search.IsKeyboardFocusWithin && cancel.IsKeyboardFocusWithin;
            report["backgroundFocusAttempt"] = new
            {
                delivery = "TextBox.Focus(); programmatic, not an OS click",
                returned = backgroundFocus,
                search.IsKeyboardFocusWithin,
                owner = WindowState(window),
                modal = WindowState(dialog),
            };
            var key = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
            var target = dialog.FocusManager?.GetFocusedElement() as Control;
            if (target is null || !ReferenceEquals(TopLevel.GetTopLevel(target), dialog))
                target = dialog;
            target.RaiseEvent(key);
            await WaitAsync(() => dialogAccessor() is null);
            await DrainAsync();
            report["escape"] = new
            {
                delivery = "RaiseEvent(KeyDown, Escape) in the modal root",
                key.Handled,
                closed = !dialog.IsVisible,
            };
            report["after"] = State(window, model);
            var checks = new Dictionary<string, bool>
            {
                ["ownerMatches"] = ownedDuringModal,
                ["initialCancelFocused"] = initialCancelFocused,
                ["backgroundFocusBlocked"] = backgroundFocusBlocked,
                ["dialogClosed"] = !dialog.IsVisible,
                ["allItemsKept"] = model.Items.Select(item => item.Id).SequenceEqual(["alpha", "beta", "gamma"]),
                ["alphaKept"] = model.Items.Any(item => item.Id == "alpha"),
                ["selectionKept"] = model.SelectedItem?.Id == "alpha",
                ["draftKept"] = model.TagText == "draft" && draft.Text == "draft",
                ["focusReturnedToOrigin"] = delete.IsKeyboardFocusWithin,
                ["ownerEnabledAfterClose"] = window.IsEffectivelyEnabled,
            };
            report["checks"] = checks;
            var failed = checks.Where(check => !check.Value).Select(check => check.Key).ToArray();
            if (failed.Length != 0)
                throw new InvalidOperationException("Native scene checks failed: " + string.Join(", ", failed));
            report["passed"] = true;
        }
        catch (Exception error)
        {
            report["error"] = error.ToString();
            throw;
        }
        finally
        {
            if (dialogAccessor() is { IsVisible: true } pending && !ReferenceEquals(pending, window))
            {
                report["cleanup"] =
                    "The modal remained open; Close(false) only releases the probe window and is not successful Escape evidence";
                pending.Close(false);
            }
            report["finishedUtc"] = DateTimeOffset.UtcNow;
            await File.WriteAllTextAsync(
                Path.Combine(outputDir, "native-scene.json"),
                JsonSerializer.Serialize(
                    report,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }
                )
            );
        }
    }

    private static object State(Window window, PageModel model) =>
        new
        {
            window = WindowState(window),
            model.SearchText,
            model.TagText,
            items = model.Items.Select(item => item.Id).ToArray(),
            selected = model.SelectedItem?.Id,
            model.ResultSummary,
        };

    private static object WindowState(Window window)
    {
        var handle = window.TryGetPlatformHandle();
        return new
        {
            window.Title,
            window.IsVisible,
            window.IsActive,
            window.IsEnabled,
            window.IsEffectivelyEnabled,
            rootEnabled = (window.Content as Control)?.IsEffectivelyEnabled,
            window.RenderScaling,
            theme = window.ActualThemeVariant.ToString(),
            size = new[] { window.ClientSize.Width, window.ClientSize.Height },
            handleKind = handle?.HandleDescriptor,
            hasPlatformHandle = handle is not null && handle.Handle != IntPtr.Zero,
            focus = Focus(window),
        };
    }

    private static object Describe(Button button)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(button);
        return new
        {
            button.Name,
            accessibleName = peer?.GetName(),
            role = peer?.GetAutomationControlType().ToString(),
            button.IsDefault,
            button.IsCancel,
        };
    }

    private static string? Focus(TopLevel root) => (root.FocusManager?.GetFocusedElement() as Control)?.Name;

    private static T Find<T>(Window root, string name)
        where T : Control => root.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static async Task DrainAsync() =>
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

    private static async Task WaitAsync(Func<bool> ready)
    {
        var start = Stopwatch.GetTimestamp();
        while (!ready())
        {
            if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(5))
                throw new TimeoutException("The normal window did not finish its modal transition.");
            await DrainAsync();
            await Task.Delay(16);
        }
    }
}
