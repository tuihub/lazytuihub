using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaUniversal.Host;

namespace AvaloniaUniversal.Measurement;

internal static class HostSemanticsProbe
{
    internal static async Task<IReadOnlyList<SceneResult>> RunAsync(
        ExperimentWindow window,
        string outputDir,
        bool switchDesigns = true,
        CancellationToken token = default
    )
    {
        var originalHost = HostInteraction.Name;
        var originalSimulation = HostInteraction.IsSimulated;
        var model = window.SearchModel;
        var results = new List<SceneResult>();
        try
        {
            if (!switchDesigns)
            {
                results.Add(await CheckAlias(Program.Design, Program.Semantic ? "semantic" : "direct"));
                return results;
            }
            Find<ComboBox>("CompositionChoice", window).SelectedIndex = 1;
            foreach (var design in new[] { "fluent", "material", "macos" })
            {
                window.SwitchDesign(design);
                results.Add(await CheckAlias(design, "semantic"));
                if (!results[^1].Passed)
                    return results;
            }

            Find<ComboBox>("CompositionChoice", window).SelectedIndex = 0;
            window.SwitchDesign("fluent");
            results.Add(await CheckAlias("fluent", "direct"));
            if (!results[^1].Passed)
                return results;

            Find<ComboBox>("CompositionChoice", window).SelectedIndex = 1;
            window.SwitchDesign("macos");
            HostInteraction.Configure(originalHost == "macos" ? "windows" : "macos");
            results.Add(await CheckAlias("macos", "semantic"));
        }
        finally
        {
            HostInteraction.Configure(originalSimulation ? originalHost : null);
        }
        return results;

        async Task<SceneResult> CheckAlias(string design, string mode)
        {
            var variant =
                $"{mode}-host-{HostInteraction.Name}-{(HostInteraction.IsSimulated ? "simulated" : "runtime")}";
            var artifacts = new SceneArtifacts(
                window,
                model,
                design,
                variant,
                Path.Combine(outputDir, design, variant)
            );
            Exception? error = null;
            try
            {
                await Settle();
                artifacts.Check(
                    "changing design retains the same business model",
                    ReferenceEquals(model, window.SearchModel)
                );
                artifacts.Check(
                    "the declared host is independent of the design",
                    HostInteraction.IsSimulated || HostInteraction.Name == originalHost
                );
                var list = Find<ListBox>("ItemsList", window);
                await Click(list.ContainerFromIndex(0)!);
                var selected = model.SelectedItem;
                await Click(Find<Control>("DeleteItem", window));
                var dialog = DialogWindow.Current
                    ?? throw new InvalidOperationException("The actual confirmation did not open.");
                await Settle();
                await artifacts.CaptureAsync("00-confirmation-open", dialog, token);
                artifacts.Trace("Meta+period under " + HostInteraction.Name + " host semantics", dialog);
                await SendKeyAsync(dialog, Key.OemPeriod, RawInputModifiers.Meta);
                await Wait(() => !HostInteraction.UsesMacCancelAlias || DialogWindow.Current is null);
                var cancelled = DialogWindow.Current is null;
                artifacts.Check(
                    "Meta+period cancellation follows host semantics",
                    cancelled == HostInteraction.UsesMacCancelAlias,
                    HostInteraction.UsesMacCancelAlias,
                    cancelled
                );
                if (!cancelled)
                {
                    await artifacts.CaptureAsync("01-non-mac-host-keeps-confirmation", dialog, token);
                    await SendKeyAsync(dialog, Key.Escape);
                    await Wait(() => DialogWindow.Current is null);
                    artifacts.Check("Escape remains the standard cancellation route", DialogWindow.Current is null);
                }
                artifacts.Check(
                    "cancellation keeps all actual items",
                    model.Items.Select(item => item.Id).SequenceEqual(["alpha", "beta", "gamma"])
                );
                artifacts.Check(
                    "cancellation keeps the actual selection",
                    ReferenceEquals(selected, model.SelectedItem)
                );
                await artifacts.CaptureAsync("02-cancelled-without-deletion", null, token);
            }
            catch (Exception exception)
            {
                error = exception;
                try
                {
                    await artifacts.CaptureAsync("failure", DialogWindow.Current, CancellationToken.None);
                }
                catch (Exception captureError)
                {
                    error = new AggregateException(exception, captureError);
                }
            }
            return await artifacts.FinishAsync(error, CancellationToken.None);
        }

        async Task Settle()
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background, token);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.UpdateLayout();
            DialogWindow.Current?.UpdateLayout();
        }

        async Task Wait(Func<bool> condition)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(5))
                    throw new TimeoutException("The confirmation did not reach the expected host-key state.");
                await Settle();
            }
            await Settle();
        }

        async Task SendKeyAsync(Window root, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            root.KeyPress(key, modifiers, PhysicalKey.None, null);
            (root.IsVisible ? root : window).KeyRelease(key, modifiers, PhysicalKey.None, null);
            await Settle();
        }

        async Task Click(Control target)
        {
            var root = TopLevel.GetTopLevel(target)!;
            var point = target
                .TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), root)!
                .Value;
            if (
                !target.IsEffectivelyEnabled
                || root.InputHitTest(point) is not Visual hit
                || !hit.GetSelfAndVisualAncestors().Contains(target)
            )
                throw new InvalidOperationException("The actual control is not hittable: " + target.Name);
            root.MouseMove(point);
            root.MouseDown(point, MouseButton.Left);
            root.MouseUp(point, MouseButton.Left);
            await Settle();
        }
    }

    private static T Find<T>(string id, Window root)
        where T : Control => root.GetVisualDescendants().OfType<T>().Single(control => control.Name == id);
}
