using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.Desktop;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ConfirmationTests
{
    public static bool IsMacOS => OperatingSystem.IsMacOS();

    [Fact]
    public Task MaterialPointerConfirmationCanDetachAndRenderTheOwnerAgain() =>
        UniversalUiTest.RunAsync(
            async ui =>
            {
                await ui.ShowAsync(new Button { Content = "Owner control" });
                var decision = Request().ShowAsync(ui.Window);
                await ui.Driver.SettleAsync();
                await ui.Driver.ClickAsync(FindAction(ui.Window, "PART_ConfirmButton"));
                Assert.True(await ui.CompleteAsync(decision));
                await ui.Driver.SettleAsync();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Assert.NotEmpty(await ui.Driver.CaptureFrameAsync(ui.Window));
            },
            AppearanceDesignOption.Material
        );

    [Fact(Skip = "Requires a macOS host", SkipUnless = nameof(IsMacOS))]
    public Task MacHostCancellationShortcutDoesNotDependOnTheVisualDesign() =>
        UniversalUiTest.RunAsync(
            async ui =>
            {
                await ui.ShowAsync(new Button { Content = "Owner control" });
                var decision = Request().ShowAsync(ui.Window);
                await ui.Driver.SettleAsync();
                await ui.Driver.KeyAsync(ui.Window, Key.OemPeriod, RawInputModifiers.Meta);
                Assert.False(await ui.CompleteAsync(decision));
            },
            AppearanceDesignOption.Material
        );

    [Theory]
    [InlineData(AppearanceDesignOption.Fluent)]
    [InlineData(AppearanceDesignOption.MacOS)]
    [InlineData(AppearanceDesignOption.Material)]
    public Task DefaultFocusCancelsWithoutMakingDestructiveEmphasisAnEnterDefault(AppearanceDesignOption design) =>
        UniversalUiTest.RunAsync(
            async ui =>
            {
                var origin = new Button { Content = "Open confirmation" };
                await ui.ShowAsync(origin);
                Assert.True(origin.Focus());
                var request = Request();
                var decision = request.ShowAsync(ui.Window);
                await ui.Driver.SettleAsync();
                var confirm = FindAction(ui.Window, "PART_ConfirmButton");
                var cancel = FindAction(ui.Window, "PART_CancelButton");
                if (confirm is ActionButton action)
                    Assert.Equal(ActionRole.Destructive, action.Role);
                else
                    Assert.Contains("universal-destructive", confirm.Classes);
                Assert.Equal(request.ConfirmText, ControlAutomationPeer.CreatePeerForElement(confirm).GetName());
                Assert.False(confirm.IsDefault);
                Assert.False(cancel.IsDefault);
                Assert.True(cancel.IsCancel);
                Assert.True(cancel.IsKeyboardFocusWithin);
                Assert.False(origin.IsEffectivelyEnabled);
                await ui.Driver.KeyAsync(ui.Window, Key.Enter);
                Assert.False(await ui.CompleteAsync(decision));
                await ui.Driver.SettleAsync();
                Assert.True(origin.IsEffectivelyEnabled);
                Assert.True(origin.IsKeyboardFocusWithin);
            },
            design
        );

    [Fact]
    public Task EscapeAndExplicitConfirmationReturnDifferentDecisions() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            await ui.ShowAsync(new Button { Content = "Owner control" });
            var request = Request();
            var escaped = request.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            await ui.Driver.KeyAsync(ui.Window, Key.Escape);
            Assert.False(await ui.CompleteAsync(escaped));

            var confirmed = request.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            var confirm = FindAction(ui.Window, "PART_ConfirmButton");
            Assert.True(confirm.Focus());
            await ui.Driver.KeyAsync(ui.Window, Key.Space);
            Assert.True(await ui.CompleteAsync(confirmed));
        });

    [Fact]
    public Task ReadingFocusAndTheEnterDefaultAreIndependent() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            await ui.ShowAsync(new Button { Content = "Owner control", IsDefault = true });
            var reading = new Confirmation("Read before choosing", "A decision is required.")
            {
                InitialButton = ConfirmationButton.None,
            };
            var undecided = reading.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            Assert.False(FindAction(ui.Window, "PART_ConfirmButton").IsKeyboardFocusWithin);
            Assert.False(FindAction(ui.Window, "PART_CancelButton").IsKeyboardFocusWithin);
            await ui.Driver.KeyAsync(ui.Window, Key.Enter);
            Assert.False(undecided.IsCompleted);
            await ui.Driver.KeyAsync(ui.Window, Key.Escape);
            Assert.False(await ui.CompleteAsync(undecided));

            var explicitDefault = new Confirmation("Continue?", "Confirm deliberately.")
            {
                InitialButton = ConfirmationButton.None,
                DefaultButton = ConfirmationButton.Confirm,
            };
            var confirmed = explicitDefault.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            Assert.False(FindAction(ui.Window, "PART_ConfirmButton").IsKeyboardFocusWithin);
            Assert.True(FindAction(ui.Window, "PART_ConfirmButton").IsDefault);
            await ui.Driver.KeyAsync(ui.Window, Key.Enter);
            Assert.True(await ui.CompleteAsync(confirmed));
        });

    [Fact]
    public Task ContentKeepsItsBindingAndCanBeShownAgainBeforeOwnerClosureCancels() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            await ui.ShowAsync(new Button { Content = "Owner control" });
            var state = new InputState();
            var editor = new TextBox();
            editor.Bind(
                TextBox.TextProperty,
                new Binding(nameof(InputState.Query)) { Source = state, Mode = BindingMode.TwoWay }
            );
            var request = new Confirmation("Review input", editor)
            {
                InitialFocus = editor,
                InitialButton = ConfirmationButton.Confirm,
            };
            var first = request.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            Assert.True(editor.IsKeyboardFocusWithin);
            await ui.Driver.TypeAsync(editor, "Dialog draft");
            Assert.Equal("Dialog draft", state.Query);
            await ui.Driver.KeyAsync(ui.Window, Key.Escape);
            Assert.False(await ui.CompleteAsync(first));

            var second = request.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            Assert.True(editor.IsKeyboardFocusWithin);
            Assert.Equal(state.Query, editor.Text);
            ui.Window.Close();
            Assert.False(await ui.CompleteAsync(second));
        });

    [Fact]
    public Task TokenCancellationAndOwnerHidingReleaseTheModalScope() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var origin = new Button { Content = "Owner control" };
            await ui.ShowAsync(origin);
            using var cancellation = new CancellationTokenSource();
            var request = Request();
            var cancelled = request.ShowAsync(ui.Window, cancellation.Token);
            await ui.Driver.SettleAsync();
            Assert.False(origin.IsEffectivelyEnabled);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ui.CompleteAsync(cancelled));
            Assert.True(origin.IsEffectivelyEnabled);

            var hidden = request.ShowAsync(ui.Window);
            await ui.Driver.SettleAsync();
            ui.Window.Hide();
            Assert.False(await ui.CompleteAsync(hidden));
            ui.Window.Show();
            await ui.Driver.SettleAsync();
            Assert.True(origin.IsEffectivelyEnabled);
            Assert.DoesNotContain(ui.Window.GetVisualDescendants().OfType<Button>(), button =>
                button.Name == "PART_ConfirmButton"
                || AutomationProperties.GetAutomationId(button) == "PART_ConfirmButton"
            );
        });

    private static Confirmation Request() =>
        new("Remove entry?", "This operation needs confirmation.")
        {
            ConfirmText = "Remove",
            Role = ActionRole.Destructive,
        };

    private static Button FindAction(Window window, string name) =>
        window
            .GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Name == name || AutomationProperties.GetAutomationId(button) == name);
}
