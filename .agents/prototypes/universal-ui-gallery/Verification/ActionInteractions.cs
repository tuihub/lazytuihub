using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class ActionInteractions
{
    private const string ConfirmLabel = "Confirm 确认";
    private const string CancelLabel = "Cancel 取消";

    internal static async Task ConfirmAsync(
        Window window,
        ConfirmationSample sample,
        InspectionArtifacts artifacts,
        string name,
        List<VerificationCheck> checks
    )
    {
        var launch = InspectionInput.Named<ActionButton>(window, "ConfirmationPreview");
        sample.SelectedTarget = sample.Targets[0];
        var before = sample.Result;
        await InspectionInput.ActivateAsync(window, launch);
        await InspectionInput.WaitAsync(() => HasDecision(window, CancelLabel), "Confirmation actions did not appear.");
        artifacts.Save(window, name + "-modal");
        checks.Add(new("Confirmation locks the background", !launch.IsEffectivelyEnabled));
        InspectionInput.Press(window, Key.Escape);
        await InspectionInput.WaitAsync(() => launch.IsEffectivelyEnabled, "Escape did not close confirmation.");
        checks.Add(
            new("Cancel does not execute the command", string.Equals(before, sample.Result, StringComparison.Ordinal))
        );
        checks.Add(
            new("Cancel restores original focus", ReferenceEquals(window.FocusManager?.GetFocusedElement(), launch))
        );
        await InspectionInput.ActivateAsync(window, launch);
        await InspectionInput.WaitAsync(() => HasDecision(window, ConfirmLabel), "Confirmation did not reopen.");
        sample.SelectedTarget = sample.Targets[1];
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(window, ConfirmLabel));
        await InspectionInput.WaitAsync(() => launch.IsEffectivelyEnabled, "Confirm did not close confirmation.");
        checks.Add(
            new(
                "Framework executes the captured target",
                string.Equals(sample.Result, "Confirmed parameter: " + sample.Targets[0], StringComparison.Ordinal),
                sample.Targets[0],
                sample.Result
            )
        );
        artifacts.Save(window, name + "-confirmed");
    }

    private static bool HasDecision(Window window, string text) =>
        window
            .GetVisualDescendants()
            .OfType<Button>()
            .Any(button =>
                button.IsEffectivelyVisible
                && string.Equals(InspectionInput.AccessibleName(button), text, StringComparison.Ordinal)
            );

    internal static async Task ButtonAsync(Window window, ActionButtonSample sample, List<VerificationCheck> checks)
    {
        var action = InspectionInput.Named<ActionButton>(window, "ActionPreview");
        sample.CanInvoke = true;
        await InspectionInput.ClickAsync(action);
        checks.Add(
            new(
                "Standard CommandParameter reaches the command",
                string.Equals(sample.Result, "CommandParameter: " + sample.Parameter, StringComparison.Ordinal)
            )
        );
        sample.CanInvoke = false;
        await InspectionInput.RenderAsync();
        checks.Add(new("CanExecute disables the actual button", !action.IsEffectivelyEnabled));
        sample.CanInvoke = true;
    }

    internal static async Task CommandBarAsync(Window window, CommandBarSample sample, List<VerificationCheck> checks)
    {
        var bar = InspectionInput.Named<CommandBar>(window, "CommandBarPreview");
        var last = bar.PrimaryItems.OfType<Button>().Last();
        await InspectionInput.ActivateAsync(window, last);
        checks.Add(
            new(
                "Narrow primary tail remains keyboard reachable",
                string.Equals(sample.Result, "CommandParameter: third", StringComparison.Ordinal)
            )
        );
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(bar, bar.OverflowLabel));
        var secondary = bar.SecondaryItems.OfType<MenuItem>().First();
        await InspectionInput.ClickAsync(secondary);
        checks.Add(
            new(
                "Actual more-menu item preserves its parameter",
                string.Equals(sample.Result, "CommandParameter: secondary", StringComparison.Ordinal)
            )
        );
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(bar, bar.OverflowLabel));
        await InspectionInput.ClickAsync(bar.SecondaryItems.OfType<ActionMenuItem>().Single());
        await InspectionInput.WaitAsync(
            () => HasDecision(window, ConfirmLabel),
            "Menu confirmation did not appear after popup closure."
        );
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(window, ConfirmLabel));
        await InspectionInput.WaitAsync(
            () => string.Equals(sample.Result, "CommandParameter: confirmed-secondary", StringComparison.Ordinal),
            "Confirmed menu command did not receive its parameter."
        );
        checks.Add(new("ActionMenuItem confirms after its real menu closes", true));
    }
}
