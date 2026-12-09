using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using LazyTuiHub.Desktop;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.Tests.UniversalUi;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed partial class DesktopTests
{
    [Fact]
    public Task PosterRowsKeepTheirGeometryWithLoadedAndMissingArtworkAndNavigateInTwoDimensions() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            using var workspace = new PluginWorkspace();
            using var host = CreateUiHost(workspace, new DesktopTestPlatform(), ui.Window);
            var library = host.Services.GetRequiredService<GameLibrary>();
            var cover = Path.Combine(workspace.DirectoryPath, "cover.png");
            using (var image = new RenderTargetBitmap(new(20, 30)))
            {
                using (var drawing = image.CreateDrawingContext())
                    drawing.FillRectangle(Brushes.CornflowerBlue, new Rect(0, 0, 20, 30));
                image.Save(cover, new PngBitmapEncoderOptions());
            }
            var titles = new[]
            {
                "A short title",
                "B a deliberately long game title that fills both reserved title lines",
                "C no artwork",
                "D fourth game",
                "E fifth game",
                "F second row",
            };
            var entries = titles
                .Concat(Enumerable.Range(0, 25).Select(index => $"G continuation {index:D2}"))
                .Append("Z final game")
                .Select(library.Add)
                .ToArray();
            library.Import(
                new(
                    "steam",
                    "42",
                    titles[0],
                    "https://store.steampowered.com/app/42/",
                    ImageUrl: new Uri(cover).AbsoluteUri
                ),
                entries[0].Id
            );
            var view = await GamesViewAsync(host.Services);
            await ui.Driver.ResizeAsync(1280, 800);
            await ui.ShowAsync(view);
            var cards = titles.Select(title => DesktopUiDriver.Named<InteractiveCard>(view, title)).ToArray();
            var artwork = cards[0]
                .GetVisualDescendants()
                .OfType<RemoteImage>()
                .Single(image => image.Source == new Uri(cover).AbsoluteUri);
            await ui.Driver.UntilAsync(() => artwork.HasImage, "The shared image component loads a local cover.");
            var rows = cards
                .GroupBy(card => card.TranslatePoint(default, view)!.Value.Y)
                .OrderBy(row => row.Key)
                .ToArray();
            Assert.Equal(2, rows.Length);
            var first = rows[0].ToArray();
            foreach (var card in first)
            {
                Assert.Equal(first[0].Bounds.Height, card.Bounds.Height, 3);
                var ratio = Assert.Single(card.GetVisualDescendants().OfType<AspectRatioBox>());
                Assert.Equal(ratio.Bounds.Width / ratio.Ratio, ratio.Bounds.Height, 3);
            }
            Assert.True(rows[1].Key > rows[0].Key + first[0].Bounds.Height);
            Assert.True(first[0].Focus());
            await ui.Driver.KeyAsync(ui.Window, Key.Right);
            Assert.True(DesktopUiDriver.Named<InteractiveCard>(view, titles[1]).IsFocused);
            await ui.Driver.KeyAsync(ui.Window, Key.Left);
            Assert.True(DesktopUiDriver.Named<InteractiveCard>(view, titles[0]).IsFocused);
            await ui.Driver.KeyAsync(ui.Window, Key.Right);
            var rowMoves = (entries.Length - 2) / first.Length;
            for (var row = 0; row < rowMoves; row++)
                await ui.Driver.KeyAsync(ui.Window, Key.Down);
            var lower = Assert.IsAssignableFrom<Control>(ui.Window.FocusManager!.GetFocusedElement());
            Assert.Equal(
                entries[1 + rowMoves * first.Length].Title,
                Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(lower).GetName()
            );
            Assert.InRange(
                lower.TranslatePoint(default, ui.Window)!.Value.Y,
                0,
                ui.Window.ClientSize.Height - lower.Bounds.Height
            );
            var scrolling = lower.GetVisualAncestors().OfType<ScrollViewer>().First();
            Assert.True(scrolling.Offset.Y > 0);
            for (var row = 0; row < rowMoves; row++)
                await ui.Driver.KeyAsync(ui.Window, Key.Up);
            var returned = Assert.IsAssignableFrom<Control>(ui.Window.FocusManager!.GetFocusedElement());
            Assert.Equal(
                titles[1],
                Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(returned).GetName()
            );
            await ui.Driver.KeyAsync(ui.Window, Key.Left);
            var restored = DesktopUiDriver.Named<InteractiveCard>(view, titles[0]);
            Assert.True(restored.IsFocused);
            Assert.InRange(
                restored.TranslatePoint(default, ui.Window)!.Value.Y,
                0,
                ui.Window.ClientSize.Height - restored.Bounds.Height
            );
            await ui.Driver.KeyAsync(ui.Window, Key.Space);
            var layout = Assert.Single(view.GetVisualDescendants().OfType<WorkspaceScaffold>());
            await ui.Driver.UntilAsync(
                () => layout.IsInspectorOpen,
                "Space opens the keyboard-focused game's inspector."
            );
            await ui.Driver.ClickAsync(DesktopUiDriver.Named<InteractiveCard>(view, titles[0]));
            await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "List view"));
            foreach (var title in titles)
                Assert.True(DesktopUiDriver.Named<InteractiveCard>(view, title).IsEffectivelyVisible);
            await ui.Driver.CaptureAsync("games-library-list");
        });

    [Fact]
    public Task GameDrawersEditResetAndReassignRealRecordsAndPreserveFailedScanDrafts() =>
        UniversalUiTest.RunAsync(
            async ui =>
            {
                using var workspace = new PluginWorkspace();
                var platform = new DesktopTestPlatform();
                using var host = CreateUiHost(workspace, platform, ui.Window);
                var token = TestContext.Current.CancellationToken;
                var library = host.Services.GetRequiredService<GameLibrary>();
                var target = library.Add("Target game");
                var folder = Directory.CreateDirectory(
                    Path.Combine(workspace.DirectoryPath, "Library", "Installed game")
                );
                await host
                    .Services.GetRequiredService<GameConnections>()
                    .ScanAsync("folder", folder.Parent!.FullName, token);
                var installed = library.Shelf().Single(game => game.Installations == 1);
                library.Import(
                    new(
                        "steam",
                        "43",
                        installed.Title,
                        "https://store.steampowered.com/app/43/",
                        Description: "Catalog description"
                    ),
                    installed.Id
                );
                var view = await GamesViewAsync(host.Services);
                await ui.Driver.ResizeAsync(1280, 800);
                await ui.ShowAsync(view);
                var layout = Assert.Single(view.GetVisualDescendants().OfType<WorkspaceScaffold>());
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<ListBoxItem>(view, "Installed"));
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<InteractiveCard>(view, installed.Title));
                await ui.Driver.UntilAsync(() => layout.IsInspectorOpen, "Selecting a game opens its inspector.");
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "Edit"));
                var drawer = OpenDrawer(view, "Edit game info");
                await ui.Driver.CaptureAsync("games-edit-drawer");
                await ui.Driver.TypeAsync(
                    DesktopUiDriver.Named<TextBox>(drawer, "Library title"),
                    "Edited installed game"
                );
                var categories = Assert.Single(drawer.GetVisualDescendants().OfType<TokenField>());
                await ui.Driver.TypeAsync(Assert.Single(categories.GetVisualDescendants().OfType<TextBox>()), "RPG");
                ui.Window.KeyTextInput(",");
                ui.Window.KeyTextInput("Story");
                await ui.Driver.KeyAsync(ui.Window, Key.Enter);
                Assert.Equal(["RPG", "Story"], categories.ItemsSource);
                await ui.Driver.KeyAsync(ui.Window, Key.Back);
                await ui.Driver.TypeAsync(
                    DesktopUiDriver.Named<TextBox>(drawer, "Description"),
                    "Personal description"
                );
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(drawer, "Save changes"));
                await ui.Driver.UntilAsync(
                    () => !layout.IsDrawerOpen,
                    "Saving a game closes its drawer and refreshes the inspector."
                );
                var saved = library.Show(installed.Id);
                Assert.Equal("Edited installed game", saved.Entry.Title);
                Assert.Equal(["RPG"], saved.Entry.Categories);
                Assert.Equal("Personal description", saved.Overrides["Description"]);
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "Edit"));
                drawer = OpenDrawer(view, "Edit game info");
                var description = drawer
                    .GetVisualDescendants()
                    .OfType<Field>()
                    .Single(field => field.Label == "Description");
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(description, "Reset to source"));
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(drawer, "Save changes"));
                await ui.Driver.UntilAsync(() => !layout.IsDrawerOpen, "Resetting a field saves the upstream value.");
                Assert.DoesNotContain("Description", library.Show(installed.Id).Overrides.Keys);
                Assert.Equal(
                    "Catalog description",
                    library.Show(installed.Id).Fields.Single(field => field.Name == "Description").Value
                );
                Assert.True(DesktopUiDriver.Named<Button>(view, "Edit").Focus(NavigationMethod.Tab));
                await ui.Driver.KeyAsync(ui.Window, Key.Tab);
                var identify = DesktopUiDriver.Named<Button>(view, "Identify");
                Assert.True(identify.IsFocused);
                await ui.Driver.ClickAsync(identify);
                drawer = OpenDrawer(view, "Identify game");
                await ui.Driver.UntilAsync(
                    () => !drawer.IsBusy,
                    "The identification drawer finishes loading its catalog suggestions."
                );
                await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                await ui.Driver.UntilAsync(
                    () => !layout.IsDrawerOpen,
                    "Closing identification returns to the inspector."
                );
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "Reassign…"));
                drawer = OpenDrawer(view, "Reassign entry");
                var targets = Assert.Single(drawer.GetVisualDescendants().OfType<ListBox>(), list =>
                    list is not SegmentedSelector
                );
                await ui.Driver.ClickAsync(targets.ContainerFromIndex(0)!);
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(drawer, "Move entry"));
                await ui.Driver.UntilAsync(() => !layout.IsDrawerOpen, "Moving the captured record closes its drawer.");
                Assert.Single(library.Show(target.Id).Availability);
                Assert.Empty(library.Show(installed.Id).Availability);
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "Sources and folders"));
                Assert.False(layout.IsInspectorOpen);
                await ui.Driver.CaptureAsync("games-sources");
                var connect = view.GetVisualDescendants()
                    .OfType<Button>()
                    .First(button => button.IsEffectivelyVisible && button.Content as string == "Connect account");
                await ui.Driver.ClickAsync(connect);
                Assert.Contains(
                    "Connect",
                    Assert.Single(view.GetVisualDescendants().OfType<DrawerFormScaffold>()).Title
                );
                await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "Scan folder…"));
                drawer = OpenDrawer(view, "Scan a folder");
                var path = DesktopUiDriver.Named<TextBox>(drawer, "Folder path");
                var missing = Path.Combine(workspace.DirectoryPath, "missing-library");
                await ui.Driver.TypeAsync(path, missing);
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(drawer, "Scan folder"));
                await ui.Driver.UntilAsync(
                    () => !string.IsNullOrEmpty(drawer.ErrorMessage),
                    "A failed scan reports its error in the drawer."
                );
                Assert.True(layout.IsDrawerOpen);
                Assert.Equal(missing, path.Text);
                await ui.Driver.UntilAsync(() => !drawer.IsBusy, "The failed scan releases its busy state.");
                var scanFocus = ui.Window.FocusManager!.GetFocusedElement();
                await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                Assert.False(
                    layout.IsDrawerOpen,
                    $"The idle failed-scan drawer closes with Escape; busy={layout.IsDrawerBusy}, prior focus={scanFocus?.GetType().Name}."
                );
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<ListBoxItem>(view, "All games"));
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(view, "Add game"));
                drawer = OpenDrawer(view, "Add game");
                await ui.Driver.TypeAsync(
                    DesktopUiDriver.Named<TextBox>(drawer, "Game title"),
                    "Created from a drawer"
                );
                await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(drawer, "Add game"));
                await ui.Driver.UntilAsync(() => !layout.IsDrawerOpen, "Adding a game closes its drawer.");
                Assert.Contains(library.Shelf(), game => game.Title == "Created from a drawer");
                Assert.True(layout.IsInspectorOpen);
                await ui.Driver.CaptureAsync("games-created-inspector");
                ui.Appearance.Change(ui.Appearance.Preferences with { Color = ColorMode.Dark });
                await ui.Driver.SettleAsync();
                await ui.Driver.CaptureAsync("games-created-inspector-dark");
            },
            AppearanceDesignOption.Material
        );

    private static DrawerFormScaffold OpenDrawer(Control view, string title) =>
        Assert.Single(view.GetVisualDescendants().OfType<DrawerFormScaffold>(), drawer =>
            drawer.Title == title && drawer.IsEffectivelyVisible
        );

    private static async Task<Control> GamesViewAsync(IServiceProvider services)
    {
        var view = services
            .GetServices<DesktopModuleDescriptor>()
            .Single(module => module.Id == "library")
            .Create(services);
        await Assert.IsAssignableFrom<IWorkspaceViewModel>(view.DataContext).InitializeAsync();
        return view;
    }
}
