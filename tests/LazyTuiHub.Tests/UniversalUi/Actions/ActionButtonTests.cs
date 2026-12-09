using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class ActionButtonTests
{
    [Fact]
    public Task EmphasisKeepsNativeCommandEnablementAndDoesNotChooseAnEnterDefault() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var command = new RecordingCommand();
            command.SetEnabled(false);
            var parameter = new object();
            var icon = new PathIcon
            {
                Data = Geometry.Parse("M0,0 L8,0 L8,8 Z"),
                Width = 16,
                Height = 16,
            };
            AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
            var content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    icon,
                    new TextBlock { Text = "Remove entry" },
                },
            };
            var action = new ActionButton
            {
                Content = content,
                Role = ActionRole.Destructive,
                Emphasis = ActionEmphasis.Prominent,
                Command = command,
                CommandParameter = parameter,
            };
            AutomationProperties.SetName(action, "Remove entry");
            await ui.ShowAsync(action);
            Assert.False(action.IsDefault);
            Assert.False(action.IsEffectivelyEnabled);
            var peer = ControlAutomationPeer.CreatePeerForElement(action);
            Assert.Equal(AutomationControlType.Button, peer.GetAutomationControlType());
            Assert.Equal("Remove entry", peer.GetName());
            Assert.Contains(icon, action.GetVisualDescendants());
            action.Emphasis = ActionEmphasis.Quiet;
            command.SetEnabled(true);
            await ui.Driver.SettleAsync();
            Assert.False(action.IsDefault);
            Assert.True(action.IsEffectivelyEnabled);
            await ui.Driver.ClickAsync(action);
            Assert.Same(parameter, Assert.Single(command.Parameters));

            action.Content = new PathIcon
            {
                Data = icon.Data,
                Width = 16,
                Height = 16,
            };
            await ui.Driver.SettleAsync();
            Assert.Contains(Assert.IsType<PathIcon>(action.Content), action.GetVisualDescendants());
            action.DataContext = new InputState();
            action.Icon = UniversalSymbol.Add;
            action.Content = "Named entry";
            await ui.Driver.SettleAsync();
            Assert.Contains(action.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Named entry");
            action.ContentTemplate = new FuncDataTemplate<string>(
                (value, _) => new TextBlock { Text = "Template " + value }
            );
            action.Content = "entry";
            await ui.Driver.SettleAsync();
            Assert.Contains(action.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Template entry");
        });
}
