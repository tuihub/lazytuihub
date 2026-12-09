using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaUniversal.Host;
using AvaloniaUniversal.Sample;

namespace AvaloniaUniversal.Measurement;

internal static class DeletionTargetProbe
{
    internal static async Task<SceneResult> RunAsync(
        ExperimentWindow window,
        string design,
        string mode,
        string outputDir,
        CancellationToken token = default
    )
    {
        var model = window.SearchModel;
        var artifacts = new SceneArtifacts(window, model, design, mode + "-deletion-target", outputDir);
        Exception? error = null;
        try
        {
            await Settle();
            var alpha = model.Items[0];
            var beta = model.Items[1];
            var gamma = model.Items[2];
            var list = Find<ListBox>("ItemsList", window);
            await Click(list.ContainerFromIndex(0)!);
            var delete = Find<Control>("DeleteItem", window);
            artifacts.Check(
                "the displayed action receives Alpha as its ordinary command parameter",
                ReferenceEquals(delete.GetValue(Button.CommandParameterProperty), alpha)
            );
            await Click(delete);
            await Wait(() => DialogWindow.Current is not null);
            var dialog = DialogWindow.Current!;
            artifacts.Check("the confirmation names the captured Alpha target", MessageNames(dialog, alpha.Title));
            await artifacts.CaptureAsync("00-alpha-requested", dialog, token);

            // Simulate a business refresh while the confirmation awaits a response.
            model.SelectedItem = beta;
            await Settle();
            artifacts.Trace("external business update selects Beta while Alpha confirmation is open", window);
            artifacts.Check(
                "the live action now points to Beta while the existing confirmation still names Alpha",
                ReferenceEquals(delete.GetValue(Button.CommandParameterProperty), beta)
                    && MessageNames(dialog, alpha.Title)
            );
            await artifacts.CaptureAsync("01-selection-changed-to-beta", dialog, token);
            await Click(Find<Button>("ConfirmDeletion", dialog));
            await Wait(() => DialogWindow.Current is null);
            CheckItems("confirming the Alpha request deletes Alpha and retains Beta", [beta.Id, gamma.Id]);
            artifacts.Check("the new selection remains Beta", ReferenceEquals(model.SelectedItem, beta));
            await artifacts.CaptureAsync("02-only-alpha-deleted", null, token);

            await Click(delete);
            await Wait(() => DialogWindow.Current is not null);
            dialog = DialogWindow.Current!;
            artifacts.Check("the second request captures Beta", MessageNames(dialog, beta.Title));
            model.Items.Remove(beta);
            model.SelectedItem = gamma;
            await Settle();
            artifacts.Trace("external business update removes Beta and selects Gamma during confirmation", window);
            artifacts.Check(
                "a removed captured target is no longer executable",
                !model.DeleteItemCommand.CanExecute(beta)
            );
            artifacts.Check("the pending confirmation still names Beta", MessageNames(dialog, beta.Title));
            await artifacts.CaptureAsync("03-captured-beta-removed", dialog, token);
            await Click(Find<Button>("ConfirmDeletion", dialog));
            await Wait(() => DialogWindow.Current is null);
            CheckItems("confirming an unavailable Beta target does not delete Gamma", [gamma.Id]);
            artifacts.Check("the surviving selection remains Gamma", ReferenceEquals(model.SelectedItem, gamma));
            await artifacts.CaptureAsync("04-unavailable-target-not-executed", null, token);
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

        void CheckItems(string name, string[] expected)
        {
            artifacts.Check(
                name,
                model.Items.Select(item => item.Id).SequenceEqual(expected),
                expected,
                model.Items.Select(item => item.Id).ToArray()
            );
            artifacts.Check(
                name + ": displayed list agrees",
                Find<ListBox>("ItemsList", window)
                    .Items.OfType<CatalogItem>()
                    .Select(item => item.Id)
                    .SequenceEqual(expected)
            );
        }

        async Task Settle()
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background, token);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.UpdateLayout();
        }

        async Task Click(Control target)
        {
            var top = TopLevel.GetTopLevel(target)!;
            var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), top)!.Value;
            if (
                !target.IsEffectivelyEnabled
                || top.InputHitTest(point) is not Visual hit
                || !hit.GetSelfAndVisualAncestors().Contains(target)
            )
                throw new InvalidOperationException("The actual control is not hittable: " + target.Name);
            artifacts.Trace("pointer click", top, target);
            top.MouseMove(point);
            top.MouseDown(point, MouseButton.Left);
            top.MouseUp(point, MouseButton.Left);
            await Settle();
        }

        async Task Wait(Func<bool> condition)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(5))
                    throw new TimeoutException("The confirmation did not reach its expected lifecycle state.");
                await Settle();
            }
            await Settle();
        }
    }

    private static T Find<T>(string id, Window root)
        where T : Control =>
        root.GetVisualDescendants()
            .OfType<T>()
            .Single(control => control.Name == id || AutomationProperties.GetAutomationId(control) == id);

    private static bool MessageNames(Window dialog, string title) =>
        dialog
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Any(text => text.Text?.Contains("“" + title + "”", StringComparison.Ordinal) == true);
}
