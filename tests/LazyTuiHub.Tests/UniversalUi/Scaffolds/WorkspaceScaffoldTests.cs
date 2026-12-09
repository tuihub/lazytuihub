using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class WorkspaceScaffoldTests
{
    [Fact]
    public Task ResizingKeepsTheDraftAndNarrowInspectorReturnsFocusToItsEntry() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var opener = new Button { Content = "Inspect the selected item" };
            var draft = new TextBox { Text = "Unsubmitted inspection draft" };
            var workspace = new WorkspaceScaffold
            {
                SubNavigation = new ListBox { Items = { "Library", "Sources" } },
                Content = opener,
                Inspector = draft,
            };
            opener.Click += (_, _) => workspace.IsInspectorOpen = true;
            await ui.Driver.ResizeAsync(1280, 800);
            await ui.ShowAsync(workspace);
            await ui.Driver.ClickAsync(opener);
            foreach (
                var (width, expected) in new[]
                {
                    (1280, WindowSizeClass.Large),
                    (1024, WindowSizeClass.Expanded),
                    (720, WindowSizeClass.Medium),
                    (390, WindowSizeClass.Compact),
                }
            )
            {
                await ui.Driver.ResizeAsync(width, 800);
                Assert.Equal(expected, workspace.SizeClass);
                Assert.Same(draft, workspace.Inspector);
                Assert.Equal("Unsubmitted inspection draft", draft.Text);
                Assert.True(draft.IsEffectivelyVisible);
            }
            await ui.Driver.KeyAsync(ui.Window, Key.Escape);
            Assert.False(workspace.IsInspectorOpen);
            Assert.True(opener.IsFocused);
            await ui.Driver.ClickAsync(opener);
            Assert.True(workspace.IsInspectorOpen);
            Assert.Same(draft, workspace.Inspector);
        });

    [Fact]
    public Task DrawerContainsKeyboardFocusBlocksTheBackgroundAndKeepsBusyDraftsOpen() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var opener = new Button { Content = "Edit item" };
            var state = new InputState { Query = "Draft to preserve" };
            var field = new TextBox();
            field.Bind(TextBox.TextProperty, new Binding(nameof(InputState.Query)) { Mode = BindingMode.TwoWay });
            var form = new DrawerFormScaffold
            {
                DataContext = state,
                Title = "Edit item",
                PrimaryButtonText = "Save",
                PrimaryCommand = new RecordingCommand(),
                Fields =
                {
                    new Field { Label = "Title", Content = field },
                },
            };
            var workspace = new WorkspaceScaffold { Content = opener, Drawer = form };
            var globalCommand = new RecordingCommand();
            var global = new Button { Content = "Global action", Command = globalCommand };
            var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { global, workspace } };
            Grid.SetRow(workspace, 1);
            opener.Click += (_, _) => workspace.IsDrawerOpen = true;
            await ui.ShowAsync(root);
            await ui.Driver.ClickAsync(opener);
            Assert.True(workspace.IsDrawerOpen);
            Assert.False(opener.Focus());
            Assert.True(global.IsEffectivelyEnabled);
            await ui.Driver.TypeAsync(field, "Changed drawer draft");
            Assert.Equal("Changed drawer draft", state.Query);
            for (var tab = 0; tab < 4; tab++)
            {
                await ui.Driver.KeyAsync(ui.Window, Key.Tab);
                var focused = Assert.IsAssignableFrom<Control>(ui.Window.FocusManager!.GetFocusedElement());
                Assert.Contains(focused, form.GetSelfAndVisualDescendants());
            }
            form.IsBusy = true;
            workspace.IsDrawerBusy = true;
            await ui.Driver.KeyAsync(ui.Window, Key.Escape);
            Assert.True(workspace.IsDrawerOpen);
            Assert.Equal("Changed drawer draft", field.Text);
            form.IsBusy = false;
            workspace.IsDrawerBusy = false;
            await ui.Driver.KeyAsync(ui.Window, Key.Escape);
            Assert.False(workspace.IsDrawerOpen);
            Assert.True(opener.IsFocused);
            await ui.Driver.ClickAsync(global);
            Assert.Single(globalCommand.Parameters);
        });
}
