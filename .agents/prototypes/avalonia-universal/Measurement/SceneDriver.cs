using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaUniversal.Host;
using AvaloniaUniversal.Sample;
using FluentAvalonia.UI.Controls;

namespace AvaloniaUniversal.Measurement;

public sealed class SceneDriver
{
    private static readonly TimeSpan InteractionBudget = TimeSpan.FromSeconds(5);
    private readonly Window window;
    private readonly PageModel model;
    private readonly Func<Window?> dialogAccessor;
    private readonly CancellationToken token;
    private readonly SceneArtifacts artifacts;
    private TextBox search = null!;
    private TextBox draft = null!;
    private ListBox list = null!;
    private int deleteRequests;

    private SceneDriver(
        Window window,
        PageModel model,
        string design,
        string variant,
        string outputDir,
        Func<Window?> dialogAccessor,
        CancellationToken token
    )
    {
        this.window = window;
        this.model = model;
        this.dialogAccessor = dialogAccessor;
        this.token = token;
        artifacts = new(window, model, design, variant, outputDir);
    }

    public static Task<SceneResult> DriveSceneAsync(
        Window window,
        PageModel model,
        string design,
        string variant,
        string outputDir,
        Func<Window?> dialogAccessor,
        CancellationToken token = default
    ) => new SceneDriver(window, model, design, variant, outputDir, dialogAccessor, token).DriveAsync();

    private async Task<SceneResult> DriveAsync()
    {
        Exception? error = null;
        try
        {
            await SettleAsync();
            search = Find<TextBox>("SearchInput");
            draft = Find<TextBox>("ActiveTags.Input");
            list = Find<ListBox>("ItemsList");
            CheckItems("initial", ["alpha", "beta", "gamma"]);
            artifacts.Check("delete is disabled with no selection", !FindAction("DeleteItem").IsEffectivelyEnabled);
            await CaptureAsync("00-initial");

            await TypeAsync(search, "gAm");
            CheckItems("search ignores case", ["gamma"]);
            CheckEditors("search input", search);
            await CaptureAsync("01-search");

            await ClickAsync(Find<Button>("SearchInput.Clear"));
            artifacts.Check(
                "clear command updates the bound search value",
                model.SearchText == "" && search.Text == "",
                "",
                search.Text
            );
            CheckItems("clear restores results", ["alpha", "beta", "gamma"]);
            CheckEditors("clear input", search);
            await CaptureAsync("02-cleared");

            await TypeAsync(draft, "Work");
            await KeyAsync(window, Key.Enter);
            artifacts.Check(
                "Enter adds the input token",
                model.Tags.SequenceEqual(["Work"]),
                new[] { "Work" },
                model.Tags.ToArray()
            );
            artifacts.Check(
                "adding a token clears its bound draft",
                model.TagText == "" && draft.Text == "",
                "",
                draft.Text
            );
            CheckItems("token filters items", ["alpha", "gamma"]);
            CheckEditors("add token", draft);
            await CaptureAsync("03-token-added");

            await TypeAsync(search, "alp");
            CheckItems("search combines with the token", ["alpha"]);
            await CaptureAsync("04-token-and-query");
            await ClickAsync(Find<Button>("SearchInput.Clear"));
            artifacts.Check(
                "clearing query keeps input tokens",
                model.Tags.SequenceEqual(["Work"]),
                new[] { "Work" },
                model.Tags.ToArray()
            );
            CheckItems("query clear keeps token filtering", ["alpha", "gamma"]);
            CheckEditors("clear with token", search);
            await CaptureAsync("05-query-cleared-token-kept");

            var remove = Find<Button>("ActiveTags.Remove.Work");
            var reached = await TabToAsync(window, remove);
            artifacts.Check("input token is keyboard reachable", reached);
            if (reached)
            {
                await KeyAsync(window, Key.Delete);
                artifacts.Check("Delete removes the focused input token", model.Tags.Count == 0, 0, model.Tags.Count);
            }
            if (model.Tags.Count != 0)
            {
                await CaptureAsync("06-token-keyboard-not-handled");
                artifacts.Trace("pointer fallback after token keyboard check failed", window, remove);
                await ClickAsync(remove);
            }
            CheckItems("removing token restores results", ["alpha", "beta", "gamma"]);
            CheckEditors("remove final token returns focus to draft (project behavior)", draft);
            await CaptureAsync("07-token-removed");

            await TypeAsync(draft, "draft");
            await SettleAsync();
            var row = list.ContainerFromIndex(0)
                ?? throw new InvalidOperationException("The first visible item has no displayed container.");
            await ClickAsync(row);
            artifacts.Check(
                "pointer selects Alpha through the native list",
                model.SelectedItem?.Id == "alpha",
                "alpha",
                model.SelectedItem?.Id
            );
            await CaptureAsync("08-before-delete");

            var originalCount = model.Items.Count;
            var dialog = await OpenDeleteAsync();
            var cancel = Find<Button>("CancelDeletion", dialog);
            var confirm = Find<Button>("ConfirmDeletion", dialog);
            artifacts.Check(
                "dialog starts on the non-destructive action",
                cancel.IsKeyboardFocusWithin,
                "CancelDeletion",
                FocusName(dialog)
            );
            await CaptureAsync("09-delete-requested", dialog);
            await KeyAsync(dialog, Key.Tab);
            artifacts.Check(
                "Tab moves to the other dialog action",
                confirm.IsKeyboardFocusWithin,
                "ConfirmDeletion",
                FocusName(dialog)
            );
            await KeyAsync(dialog, Key.Tab);
            artifacts.Check(
                "dialog Tab navigation cycles within the dialog",
                cancel.IsKeyboardFocusWithin,
                "CancelDeletion",
                FocusName(dialog)
            );
            await KeyAsync(dialog, Key.Enter);
            await WaitAsync(() => dialogAccessor() is null, "Cancel did not close the dialog.");
            artifacts.Check(
                "Return on Cancel does not execute deletion",
                model.Items.Count == originalCount && model.Items.Any(item => item.Id == "alpha"),
                originalCount,
                model.Items.Count
            );
            CheckDraftAndIdentity("cancel by Return");
            await CaptureAsync("10-cancelled-by-return");

            dialog = await OpenDeleteAsync();
            await KeyAsync(dialog, Key.Escape);
            await WaitAsync(() => dialogAccessor() is null, "Escape did not cancel the dialog.");
            artifacts.Check(
                "Escape does not execute deletion",
                model.Items.Count == originalCount,
                originalCount,
                model.Items.Count
            );
            CheckDraftAndIdentity("cancel by Escape");
            await CaptureAsync("11-cancelled-by-escape");

            if (HostInteraction.UsesMacCancelAlias)
            {
                dialog = await OpenDeleteAsync();
                await KeyAsync(dialog, Key.OemPeriod, RawInputModifiers.Meta);
                var cancelledByShortcut = await UntilAsync(() => dialogAccessor() is null);
                artifacts.Check("Command-period cancels the dialog", cancelledByShortcut, true, cancelledByShortcut);
                if (!cancelledByShortcut)
                {
                    await CaptureAsync("12-command-period-not-handled", dialogAccessor());
                    artifacts.Trace("actual Cancel after unhandled Command-period", dialogAccessor()!);
                    await ClickAsync(Find<Button>("CancelDeletion", dialogAccessor()));
                    await WaitAsync(
                        () => dialogAccessor() is null,
                        "Pointer Cancel did not close the dialog after the shortcut check."
                    );
                }
                artifacts.Check(
                    "Command-period does not execute deletion",
                    model.Items.Count == originalCount,
                    originalCount,
                    model.Items.Count
                );
                CheckDraftAndIdentity(
                    cancelledByShortcut ? "cancel by Command-period" : "pointer recovery after unhandled Command-period"
                );
                await CaptureAsync(
                    cancelledByShortcut ? "12-cancelled-by-command-period" : "12-pointer-cancel-after-shortcut-failure"
                );
            }

            dialog = await OpenDeleteAsync();
            confirm = Find<Button>("ConfirmDeletion", dialog);
            var confirmReached = await TabToAsync(dialog, confirm);
            artifacts.Check("confirmation action is keyboard reachable", confirmReached);
            if (!confirmReached)
                throw new InvalidOperationException("Keyboard navigation could not reach the confirmation action.");
            await CaptureAsync("13-confirm-focused", dialog);
            await KeyAsync(dialog, Key.Space);
            await WaitAsync(
                () => dialogAccessor() is null,
                "Space on the focused confirmation action did not close the dialog."
            );
            artifacts.Check(
                "confirmation deletes only the selected item",
                model.Items.Count == originalCount - 1 && model.Items.All(item => item.Id != "alpha"),
                originalCount - 1,
                model.Items.Count
            );
            CheckItems("confirmed visible items", ["beta", "gamma"]);
            CheckDraftAndIdentity("confirmed deletion");
            artifacts.Check(
                "selection does not refer to a deleted item",
                model.SelectedItem is null || model.Items.Contains(model.SelectedItem)
            );
            await CaptureAsync("14-confirmed");
        }
        catch (Exception exception)
        {
            error = exception;
            try
            {
                await CaptureAsync("failure", dialogAccessor());
            }
            catch (Exception captureError)
            {
                error = new AggregateException(exception, captureError);
            }
        }
        return await artifacts.FinishAsync(error, CancellationToken.None);
    }

    private void CheckItems(string step, string[] expected)
    {
        var actual = list.Items.OfType<CatalogItem>().Select(item => item.Id).ToArray();
        artifacts.Check(step + ": native list content", actual.SequenceEqual(expected), expected, actual);
        var labels = list.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Text)
            .ToArray();
        artifacts.Check(
            step + ": displayed titles",
            model.VisibleItems.All(item => labels.Contains(item.Title)),
            model.VisibleItems.Select(item => item.Title).ToArray(),
            labels
        );
        var live = ControlAutomationPeer
            .CreatePeerForElement(Find<TextBlock>("ResultSummary"))
            ?.GetLiveSetting()
            .ToString();
        artifacts.Check(
            step + ": result summary exposes live metadata",
            live is "Polite" or "Assertive",
            "Polite or Assertive",
            live
        );
        artifacts.Check(
            step + ": result summary reads back through binding",
            Find<TextBlock>("ResultSummary").Text == model.ResultSummary,
            model.ResultSummary,
            Find<TextBlock>("ResultSummary").Text
        );
    }

    private void CheckEditors(string step, TextBox focused)
    {
        artifacts.Check(step + ": search editor identity", ReferenceEquals(search, Find<TextBox>("SearchInput")));
        artifacts.Check(step + ": draft editor identity", ReferenceEquals(draft, Find<TextBox>("ActiveTags.Input")));
        artifacts.Check(step + ": editing focus", focused.IsKeyboardFocusWithin, focused.Name, FocusName(window));
    }

    private void CheckDraftAndIdentity(string step)
    {
        artifacts.Check(
            step + ": pending draft survives",
            model.TagText == "draft" && draft.Text == "draft",
            "draft",
            draft.Text
        );
        artifacts.Check(step + ": search editor survives", ReferenceEquals(search, Find<TextBox>("SearchInput")));
        artifacts.Check(step + ": draft editor survives", ReferenceEquals(draft, Find<TextBox>("ActiveTags.Input")));
        var focused = window.FocusManager?.GetFocusedElement() as Control;
        artifacts.Check(
            step + ": focus returns to a live owner control",
            focused is not null
                && focused.IsEffectivelyVisible
                && focused.IsEffectivelyEnabled
                && TopLevel.GetTopLevel(focused) == window,
            "live owner control",
            FocusName(window)
        );
    }

    private Control FindAction(string name)
    {
        var visible = window
            .GetVisualDescendants()
            .OfType<Control>()
            .SingleOrDefault(control =>
                (control.Name == name || AutomationProperties.GetAutomationId(control) == name)
                && control.IsEffectivelyVisible
            );
        if (visible is not null)
            return visible;
        return window
            .GetVisualDescendants()
            .OfType<FACommandBar>()
            .SelectMany(bar => bar.PrimaryCommands.Concat(bar.SecondaryCommands))
            .OfType<Control>()
            .Single(control => control.Name == name || AutomationProperties.GetAutomationId(control) == name);
    }

    private async Task<Window> OpenDeleteAsync()
    {
        deleteRequests++;
        var action = FindAction("DeleteItem");
        if (!action.IsEffectivelyVisible || TopLevel.GetTopLevel(action) is null)
        {
            var bar = window
                .GetVisualDescendants()
                .OfType<FACommandBar>()
                .Single(candidate =>
                    candidate.PrimaryCommands.Concat(candidate.SecondaryCommands).OfType<Control>().Contains(action)
                );
            var more = bar.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "MoreButton");
            await ClickAsync(more);
            await WaitAsync(
                () => action.IsEffectivelyVisible && TopLevel.GetTopLevel(action) is not null,
                "The action did not appear in the actual overflow popup."
            );
            await artifacts.CaptureRootAsync(TopLevel.GetTopLevel(action)!, $"action-overflow-{deleteRequests}", token);
        }
        await ClickAsync(action);
        await WaitAsync(
            () => dialogAccessor() is { IsVisible: true },
            "The destructive command did not request its owner dialog."
        );
        return dialogAccessor()!;
    }

    private async Task<bool> TabToAsync(TopLevel root, Control target)
    {
        var visited = new HashSet<IInputElement>(ReferenceEqualityComparer.Instance);
        while (true)
        {
            var focused = root.FocusManager?.GetFocusedElement();
            if (ReferenceEquals(focused, target) || target.IsKeyboardFocusWithin)
                return true;
            if (focused is not null && !visited.Add(focused))
                return false;
            await KeyAsync(root, Key.Tab);
            if (focused is null && root.FocusManager?.GetFocusedElement() is null)
                return false;
        }
    }

    private async Task ClickAsync(Control target)
    {
        var root = TopLevel.GetTopLevel(target)
            ?? throw new InvalidOperationException("The input target has no displayed root.");
        Point point = default;
        await WaitAsync(
            () =>
            {
                var position = target.TranslatePoint(new(target.Bounds.Width / 2, target.Bounds.Height / 2), root);
                if (position is null || !target.IsEffectivelyVisible || !target.IsEffectivelyEnabled)
                    return false;
                point = position.Value;
                return root.InputHitTest(point) is Visual hit && hit.GetSelfAndVisualAncestors().Contains(target);
            },
            "The control did not become hittable: " + target.Name
        );
        artifacts.Trace("pointer click", root, target);
        root.MouseMove(point);
        root.MouseDown(point, MouseButton.Left);
        root.MouseUp(point, MouseButton.Left);
        await SettleAsync();
    }

    private async Task TypeAsync(TextBox target, string value)
    {
        await ClickAsync(target);
        artifacts.Trace("TextBox.SelectAll prepares selection; text arrives through KeyTextInput", window, target);
        target.SelectAll();
        TopLevel.GetTopLevel(target)!.KeyTextInput(value);
        await SettleAsync();
    }

    private async Task KeyAsync(TopLevel root, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        artifacts.Trace("key " + modifiers + " " + key, root);
        root.KeyPress(key, modifiers, PhysicalKey.None, null);
        var releaseRoot = root.IsVisible ? root : window;
        releaseRoot.KeyRelease(key, modifiers, PhysicalKey.None, null);
        await SettleAsync();
    }

    private async Task WaitAsync(Func<bool> condition, string error)
    {
        if (!await UntilAsync(condition))
            throw new InvalidOperationException(error);
    }

    private async Task<bool> UntilAsync(Func<bool> condition)
    {
        var started = Stopwatch.GetTimestamp();
        while (!condition())
        {
            if (Stopwatch.GetElapsedTime(started) >= InteractionBudget)
                return false;
            await SettleAsync();
            await Task.Delay(16, token);
        }
        return true;
    }

    private async Task SettleAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background, token);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        window.UpdateLayout();
        dialogAccessor()?.UpdateLayout();
    }

    private Task CaptureAsync(string name, Window? dialog = null) => artifacts.CaptureAsync(name, dialog, token);

    private T Find<T>(string name, TopLevel? root = null)
        where T : Control =>
        (root ?? window)
            .GetVisualDescendants()
            .OfType<T>()
            .Single(control => control.Name == name || AutomationProperties.GetAutomationId(control) == name);

    private static string? FocusName(TopLevel root)
    {
        if (root.FocusManager?.GetFocusedElement() is not Control control)
            return null;
        var automationId = AutomationProperties.GetAutomationId(control);
        return string.IsNullOrEmpty(automationId) ? control.Name : automationId;
    }
}
