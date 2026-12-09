using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using LazyTuiHub.Desktop;
using LazyTuiHub.Desktop.Settings.General;
using LazyTuiHub.Desktop.Settings.Plugins;
using LazyTuiHub.Plugins;
using LazyTuiHub.Tests.UniversalUi;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed partial class DesktopTests
{
    [Fact]
    public async Task AppearanceChangesColorImmediatelyButKeepsTheDesignUntilRestart()
    {
        using var workspace = new PluginWorkspace();
        var settings = new AppearanceSettings(workspace.Database + ".desktop.json");
        settings.Save(new(AppearanceDesignOption.Fluent, ColorMode.Light));
        await UniversalUiTest.RunAsync(
            async ui =>
            {
                var appearance = ui.Appearance;
                var app = Assert.IsType<DesktopApp>(Application.Current);
                using var operations = new DesktopSession();
                var model = new AppearanceSectionViewModel(appearance, operations.RunAsync);
                var view = new AppearanceSectionView { DataContext = model };
                await ui.ShowAsync(view);
                var styles = app.Styles.ToArray();
                var color = DesktopUiDriver.Named<SegmentedSelector>(view, "Color mode");
                await ui.Driver.ClickAsync(color.ContainerFromItem(ColorMode.Light)!);
                await ui.Driver.KeyAsync(ui.Window, Key.End);
                Assert.Equal(ColorMode.Dark, model.Color);
                Assert.Equal(ThemeVariant.Dark, app.ActualThemeVariant);
                var designs = DesktopUiDriver.Named<ComboBox>(view, "Design system");
                await ui.Driver.ClickAsync(designs);
                await ui.Driver.KeyAsync(TopLevel.GetTopLevel(designs)!, Key.End);
                await ui.Driver.KeyAsync(TopLevel.GetTopLevel(designs)!, Key.Enter);
                Assert.Equal(AppearanceDesignOption.Material, model.Design);
                Assert.True(model.RestartRequired);
                Assert.Equal(UniversalDesign.Fluent, appearance.EffectiveDesign);
                Assert.Equal(styles, app.Styles.ToArray());
                Assert.Equal(new(AppearanceDesignOption.Material, ColorMode.Dark), settings.Load());
                var coldStart = new DesktopAppearance(settings, NullLogger<DesktopAppearance>.Instance);
                Assert.Equal(UniversalDesign.Material, coldStart.EffectiveDesign);
                await ui.Driver.CaptureAsync("settings-appearance-restart-required");
            },
            settings: settings
        );
    }

    [Fact]
    public async Task PluginPreferenceChangesKeepTheActiveSessionAndApplyOnColdOpen()
    {
        using var workspace = new PluginWorkspace();
        const string pluginId = "lazytuihub.plugin.tuihub.articles";
        using (var host = CreateHost(workspace))
        {
            var model = new PluginsSettingsViewModel(
                host.Services.GetRequiredService<PluginOperations>(),
                host.Services.GetRequiredService<DesktopSession>().RunAsync
            );
            await model.InitializeAsync();
            var articles = model.Items.Single(item => item.Id == pluginId);
            Assert.True(articles.CanToggle);
            Assert.True(articles.IsEnabled);
            articles.IsEnabled = false;
            await articles.SaveCommand.ExecutionTask!;
            Assert.True(articles.RequiresRestart);
            Assert.True(model.RestartRequired);
            Assert.Equal(
                "active",
                host.Services.GetRequiredService<PluginRuntime>()
                    .List()
                    .Single(item => item.Saved.Spec.Id == pluginId)
                    .Activation
            );
            Assert.Contains(host.Services.GetServices<LazyTuiHub.Sdk.Avalonia.DesktopModuleDescriptor>(), module =>
                module.Title == "Reader"
            );
        }
        using var restarted = CreateHost(workspace);
        Assert.Equal(
            "disabled",
            restarted
                .Services.GetRequiredService<PluginRuntime>()
                .List()
                .Single(item => item.Saved.Spec.Id == pluginId)
                .Activation
        );
        Assert.DoesNotContain(
            restarted.Services.GetServices<LazyTuiHub.Sdk.Avalonia.DesktopModuleDescriptor>(),
            module => module.Title == "Reader"
        );
    }
}
