using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class FieldTests
{
    [Fact]
    public Task ValidationDescriptionsFollowTheCurrentInputAndReleaseThePreviousOne() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var state = new InputState();
            var first = new TextBox();
            var field = new Field
            {
                Label = "Endpoint",
                Description = "Use an HTTPS address",
                Content = first,
            };
            field.Bind(Field.ErrorTextProperty, new Binding(nameof(InputState.Error)) { Source = state });
            await ui.ShowAsync(field);
            var firstPeer = ControlAutomationPeer.CreatePeerForElement(first);
            Assert.Equal("Endpoint", firstPeer.GetName());
            Assert.Contains("Use an HTTPS address", firstPeer.GetHelpText());
            Assert.NotNull(AutomationProperties.GetLabeledBy(first));

            state.Error = "The address is not available";
            await ui.Driver.SettleAsync();
            Assert.Contains("The address is not available", firstPeer.GetHelpText());
            state.Error = null;
            await ui.Driver.SettleAsync();
            Assert.DoesNotContain("not available", firstPeer.GetHelpText());

            var replacement = new TextBox();
            field.Content = new StackPanel { Children = { replacement } };
            field.LabelTarget = replacement;
            await ui.Driver.SettleAsync();
            Assert.Null(AutomationProperties.GetLabeledBy(first));
            Assert.True(string.IsNullOrEmpty(AutomationProperties.GetHelpText(first)));
            var replacementPeer = ControlAutomationPeer.CreatePeerForElement(replacement);
            Assert.Equal("Endpoint", replacementPeer.GetName());

            state.Error = "Try another endpoint";
            await ui.Driver.SettleAsync();
            Assert.Contains("Try another endpoint", replacementPeer.GetHelpText());
            Assert.True(string.IsNullOrEmpty(AutomationProperties.GetHelpText(first)));
        });
}
