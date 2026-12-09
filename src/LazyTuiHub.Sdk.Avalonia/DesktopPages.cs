using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LazyTuiHub.Sdk.Avalonia;

public static class DesktopPages
{
    public static void AddDesktopPage<TView, TViewModel>(
        this PluginServices registration,
        string id,
        string title,
        DesktopModuleOptions? options = null
    )
        where TView : Control, new()
        where TViewModel : class
    {
        registration.AddDesktopPage(id, title, ViewFactory<TView, TViewModel>(registration.Services), options);
    }

    public static void AddDesktopPage<TView>(
        this PluginServices registration,
        string id,
        string title,
        DesktopModuleOptions? options = null
    )
        where TView : Control, new() => registration.AddDesktopPage(id, title, _ => new TView(), options);

    /// <summary>Registers a view factory. Register disposable view models with Services so the workspace provider owns their lifetime.</summary>
    public static void AddDesktopPage(
        this PluginServices registration,
        string id,
        string title,
        Func<IServiceProvider, Control> create,
        DesktopModuleOptions? options = null
    )
    {
        options ??= new();
        registration.Pages.Add(new(id, title, $"UniversalIcon.{options.Icon}"));
        registration.Services.AddSingleton(new DesktopModuleDescriptor(registration.Id, id, title, options, create));
    }

    public static void AddDesktopSettingsSection<TView, TViewModel>(
        this PluginServices registration,
        string id,
        string title,
        DesktopSettingsSectionOptions? options = null
    )
        where TView : Control, new()
        where TViewModel : class
    {
        registration.AddDesktopSettingsSection(
            id,
            title,
            ViewFactory<TView, TViewModel>(registration.Services),
            options
        );
    }

    public static void AddDesktopSettingsSection<TView>(
        this PluginServices registration,
        string id,
        string title,
        DesktopSettingsSectionOptions? options = null
    )
        where TView : Control, new() => registration.AddDesktopSettingsSection(id, title, _ => new TView(), options);

    public static void AddDesktopSettingsSection(
        this PluginServices registration,
        string id,
        string title,
        Func<IServiceProvider, Control> create,
        DesktopSettingsSectionOptions? options = null
    ) =>
        registration.Services.AddSingleton(
            new DesktopSettingsSectionDescriptor(registration.Id, id, title, options ?? new(), create)
        );

    private static Func<IServiceProvider, Control> ViewFactory<TView, TViewModel>(IServiceCollection services)
        where TView : Control, new()
        where TViewModel : class
    {
        services.TryAddTransient<TViewModel>();
        return provider => new TView { DataContext = provider.GetRequiredService<TViewModel>() };
    }
}
