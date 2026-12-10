using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.Desktop;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class NavigationAndPageLayoutTests
{
    private sealed class NavItem(string id, string title)
    {
        public string Id { get; } = id;
        public string Title { get; set; } = title;

        public override string ToString() => Title;
    }

    private sealed class WorkspaceNavState(ObservableCollection<NavItem> items)
    {
        public ObservableCollection<NavItem> Items { get; } = items;
    }

    [Theory]
    [InlineData(AppearanceDesignOption.MacOS, true)]
    [InlineData(AppearanceDesignOption.Fluent, true)]
    [InlineData(AppearanceDesignOption.Material, false)]
    public Task ShellCoordinatesPrimaryAndSecondaryNavigationAcrossWidthsWithoutLosingToggle(
        AppearanceDesignOption design,
        bool expectsMerged
    ) =>
        UniversalUiTest.RunAsync(
            async ui =>
            {
                var smartViews = new ObservableCollection<NavItem>
                {
                    new("unread", "Unread"),
                    new("all", "All articles"),
                };
                var section = new NavigationSection();
                section.Bind(
                    NavigationSection.ItemsSourceProperty,
                    new Avalonia.Data.Binding(nameof(WorkspaceNavState.Items))
                );
                var navList = new NavigationList
                {
                    Header = "Reader",
                    SelectedItem = smartViews[0],
                    Sections = { section },
                };
                var page = new PageScaffold
                {
                    Title = "Unread",
                    Body = new TextBlock { Text = "Article feed" },
                };
                var workspace = new WorkspaceScaffold
                {
                    DataContext = new WorkspaceNavState(smartViews),
                    LayoutMode = WorkspaceLayoutMode.NavigatorContentInspector,
                    SubNavigation = navList,
                    Content = page,
                    Inspector = new Border { Child = new TextBlock { Text = "Reader detail" } },
                    KeepInspectorVisible = true,
                };
                var shell = new AppShellScaffold
                {
                    Destinations = new[] { "Reader", "Games" },
                    FooterDestinations = new[] { "Settings" },
                    SelectedDestination = "Reader",
                    Content = workspace,
                };
                await ui.Driver.ResizeAsync(1240, 760);
                await ui.ShowAsync(shell);

                Assert.Equal(expectsMerged, navList.Classes.Contains("embedded"));
                Assert.Same(smartViews, section.ItemsSource);
                Assert.Same(smartViews[0], navList.GetVisualDescendants().OfType<ListBox>().Single().SelectedItem);
                var workspaceNavSurface = workspace
                    .GetVisualDescendants()
                    .OfType<Border>()
                    .First(border => border.Classes.Contains("universal-workspace-navigation"));
                Assert.Equal(!expectsMerged, workspaceNavSurface.IsEffectivelyVisible);

                await ui.Driver.ResizeAsync(1050, 760);
                if (design == AppearanceDesignOption.MacOS)
                {
                    Assert.True(shell.IsPaneOpen);
                    Assert.True(navList.IsEffectivelyVisible);
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(shell, "Toggle navigation"));
                    Assert.False(shell.IsPaneOpen);
                    var pageToggle = DesktopUiDriver.Named<Button>(page, "Toggle navigation");
                    Assert.True(pageToggle.IsEffectivelyVisible);
                    await ui.Driver.ClickAsync(pageToggle);
                    Assert.True(shell.IsPaneOpen);
                    Assert.True(navList.IsEffectivelyVisible);

                    UniversalMotion.SetReducedMotion(Avalonia.Application.Current!, true);
                    try
                    {
                        await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(shell, "Toggle navigation"));
                        Assert.False(shell.IsPaneOpen);
                        Assert.False(navList.IsEffectivelyVisible);
                        await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(page, "Toggle navigation"));
                        Assert.True(shell.IsPaneOpen);
                        Assert.True(navList.IsEffectivelyVisible);
                    }
                    finally
                    {
                        UniversalMotion.SetReducedMotion(Avalonia.Application.Current!, false);
                    }
                }
                else if (design == AppearanceDesignOption.Fluent)
                {
                    Assert.False(shell.IsPaneOpen);
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(shell, "Toggle navigation"));
                    Assert.True(shell.IsPaneOpen);
                    Assert.True(navList.IsEffectivelyVisible);
                    await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                    Assert.False(shell.IsPaneOpen);
                }
                else
                {
                    Assert.True(workspaceNavSurface.IsEffectivelyVisible);
                }

                await ui.Driver.ResizeAsync(540, 760);
                var toggleName = expectsMerged ? "Toggle navigation" : "Show navigation";
                var toggle = DesktopUiDriver.Named<Button>(shell, toggleName);
                await ui.Driver.ClickAsync(toggle);
                if (expectsMerged)
                {
                    Assert.True(shell.IsPaneOpen);
                    Assert.True(navList.IsEffectivelyVisible);
                    await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                    Assert.False(shell.IsPaneOpen);
                }
                else
                {
                    Assert.True(workspace.IsSubNavigationDrawerOpen);
                    Assert.True(navList.IsEffectivelyVisible);
                    await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                    Assert.False(workspace.IsSubNavigationDrawerOpen);
                }

                // Fallback toggle remains reachable even when Content does not use PageScaffold.
                workspace.Content = new Border { Child = new TextBlock { Text = "Custom raw view" } };
                await ui.Driver.SettleAsync();
                Assert.NotNull(DesktopUiDriver.Named<Button>(shell, toggleName));
            },
            design
        );

    [Fact]
    public Task NavigationListCoordinatesCrossSectionSelectionAndReconcilePreservesSelection() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var primary = new ObservableCollection<NavItem> { new("all", "All"), new("unread", "Unread") };
            var sources = new ObservableCollection<NavItem> { new("feed-a", "Feed A"), new("feed-b", "Feed B") };
            var firstSection = new NavigationSection { ItemsSource = primary };
            var secondSection = new NavigationSection { Header = "Sources", ItemsSource = sources };
            var nav = new NavigationList
            {
                Header = "Library",
                SelectedItem = primary[0],
                Sections = { firstSection, secondSection },
            };
            await ui.ShowAsync(nav);

            var listBoxes = nav.GetVisualDescendants().OfType<ListBox>().ToArray();
            Assert.Equal(2, listBoxes.Length);
            Assert.Same(primary[0], listBoxes[0].SelectedItem);
            Assert.Null(listBoxes[1].SelectedItem);

            var selectionChanges = 0;
            nav.PropertyChanged += (_, change) =>
            {
                if (change.Property == NavigationList.SelectedItemProperty)
                    selectionChanges++;
            };

            listBoxes[1].SelectedItem = sources[1];
            await ui.Driver.SettleAsync();
            Assert.Same(sources[1], nav.SelectedItem);
            Assert.Null(listBoxes[0].SelectedItem);
            Assert.Equal(1, selectionChanges);

            var keptReference = sources[1];
            CollectionSync.Reconcile(
                sources,
                [("feed-c", "Feed C"), ("feed-b", "Feed B Updated")],
                item => item.Id,
                entry => entry.Item1,
                entry => new NavItem(entry.Item1, entry.Item2),
                (item, entry) => item.Title = entry.Item2,
                StringComparer.Ordinal
            );
            await ui.Driver.SettleAsync();

            Assert.Same(keptReference, nav.SelectedItem);
            Assert.Same(keptReference, listBoxes[1].SelectedItem);
            Assert.Equal("Feed B Updated", keptReference.Title);
            Assert.Equal(1, selectionChanges);

            nav.SelectedItem = null;
            await ui.Driver.SettleAsync();
            Assert.Null(listBoxes[0].SelectedItem);
            Assert.Null(listBoxes[1].SelectedItem);
        });

    [Fact]
    public Task PageScaffoldBodyLayoutSwitchesFramingWithoutLosingBody() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var editor = new TextBox { Text = "Unsaved body state" };
            var page = new PageScaffold
            {
                Title = "Settings",
                BodyLayout = PageBodyLayout.Fill,
                BodyMaxWidth = 640,
                Body = editor,
            };
            await ui.ShowAsync(page);

            foreach (
                var layout in new[]
                {
                    PageBodyLayout.Padded,
                    PageBodyLayout.Scrollable,
                    PageBodyLayout.Form,
                    PageBodyLayout.Reading,
                    PageBodyLayout.Fill,
                }
            )
            {
                page.BodyLayout = layout;
                await ui.Driver.SettleAsync();
                Assert.Same(editor, page.Body);
                Assert.Equal("Unsaved body state", editor.Text);
                Assert.True(editor.IsEffectivelyVisible);
                var bodyScroll = editor.FindAncestorOfType<ScrollViewer>();
                var expectsScroll =
                    layout is PageBodyLayout.Scrollable or PageBodyLayout.Form or PageBodyLayout.Reading;
                Assert.Equal(expectsScroll, bodyScroll is not null);
            }
        });
}
