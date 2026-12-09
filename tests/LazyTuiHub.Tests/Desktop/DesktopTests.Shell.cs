using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.Desktop;
using LazyTuiHub.Desktop.Settings;
using LazyTuiHub.Desktop.Settings.Developer;
using LazyTuiHub.Desktop.Settings.Plugins;
using LazyTuiHub.Desktop.Settings.Storage;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed partial class DesktopTests
{
    [Fact]
    public Task TheConnectionPageOpensPluginModulesAndKeepsAdministrationInSettings() =>
        RunUiAsync(async () =>
        {
            using var workspace = new PluginWorkspace();
            var window = DesktopLauncher.CreateWindow(
                ConnectionOptions(workspace),
                (args, configure) => ApplicationHost.CreateDesktop(args, configure),
                Assert.IsType<DesktopApp>(Application.Current).Appearance
            );
            var root = Assert.IsType<AppShellViewModel>(window.DataContext);
            window.Show();
            var driver = new DesktopUiDriver(window, TestContext.Current.CancellationToken);
            try
            {
                await root.InitializeAsync();
                await driver.SettleAsync();
                Assert.Same(root.Connection, root.CurrentContent);
                Assert.False(File.Exists(workspace.Database));
                await driver.CaptureAsync("connection-local");
                await driver.TypeAsync(
                    DesktopUiDriver.Named<TextBox>(window, "Workspace database"),
                    workspace.Database
                );
                await driver.ClickAsync(DesktopUiDriver.Named<Button>(window, "Open workspace"));
                await driver.UntilAsync(
                    () => root.Workspace?.ActiveContent is not null,
                    "Opening the chosen workspace loads its first plugin module."
                );
                Assert.Equal(
                    new[] { "Reader", "Games" },
                    root.Workspace!.Navigation.Select(destination => destination.Title)
                );
                var reader = root.Workspace.ActiveContent;
                root.Workspace.SelectedDestination = root.Workspace.Navigation.Single(destination =>
                    destination.Title == "Games"
                );
                await root.Workspace.NavigateCommand.ExecutionTask!;
                Assert.NotSame(reader, root.Workspace.ActiveContent);
                root.Workspace.SelectedDestination = root.Workspace.Navigation[0];
                await root.Workspace.NavigateCommand.ExecutionTask!;
                Assert.Same(reader, root.Workspace.ActiveContent);
                await driver.KeyAsync(
                    window,
                    Key.OemComma,
                    OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control
                );
                await root.Workspace.NavigateCommand.ExecutionTask!;
                await driver.SettleAsync();
                var settings = Assert.IsType<SettingsWorkspaceViewModel>(root.Workspace.ActiveContent!.DataContext);
                foreach (var section in new[] { "plugins", "storage", "developer" })
                {
                    settings.SelectSection(section);
                    await settings.InitializeSelectedCommand.ExecutionTask!;
                    await driver.SettleAsync();
                    Assert.Null(settings.ErrorMessage);
                    Assert.NotNull(settings.ActiveContent);
                    Assert.True(
                        section switch
                        {
                            "plugins" => window.GetVisualDescendants().OfType<PluginsSettingsView>().Any(),
                            "storage" => window.GetVisualDescendants().OfType<StorageRetentionView>().Any(),
                            _ => window.GetVisualDescendants().OfType<DeveloperSettingsView>().Any(),
                        },
                        $"The {section} section renders its actual view."
                    );
                    await driver.CaptureAsync($"shell-settings-{section}");
                }
                await driver.KeyAsync(
                    window,
                    Key.K,
                    OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control
                );
                await driver.UntilAsync(
                    () => window.OwnedWindows.Count == 1,
                    "The host command shortcut opens the operations palette."
                );
                var palette = Assert.Single(window.OwnedWindows);
                Assert.NotEmpty(palette.GetVisualDescendants().OfType<SearchField>());
                palette.Close();
                await root.OpenOperationsCommand.ExecutionTask!;
            }
            finally
            {
                window.Close();
                await driver.UntilAsync(
                    () => !window.IsVisible,
                    "Closing the real shell drains and disposes its workspace."
                );
            }
        });
}
