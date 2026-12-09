using Avalonia.Controls;
using Avalonia.Input;

namespace LazyTuiHub.Desktop;

internal sealed class ShellWindowLifetime
{
    private readonly Window window;
    private readonly AppShellViewModel model;
    private readonly NativeMenu viewMenu = new();
    private bool closing;
    private bool stopped;

    internal ShellWindowLifetime(Window window, AppShellViewModel model)
    {
        this.window = window;
        this.model = model;
        var modifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        window.KeyBindings.Add(new() { Gesture = new(Key.OemComma, modifier), Command = model.OpenSettingsCommand });
        window.KeyBindings.Add(new() { Gesture = new(Key.K, modifier), Command = model.OpenOperationsCommand });
        if (OperatingSystem.IsMacOS())
        {
            InstallMenu();
            model.WorkspaceChanged += UpdateMenu;
        }
        window.Opened += Opened;
        window.Closing += Closing;
    }

    private async void Opened(object? sender, EventArgs args) => await model.InitializeAsync();

    private void InstallMenu()
    {
        var app = new NativeMenu();
        app.Items.Add(
            new NativeMenuItem("Settings…")
            {
                Gesture = new(Key.OemComma, KeyModifiers.Meta),
                Command = model.OpenSettingsCommand,
            }
        );
        var sidebar = new NativeMenuItem("Show Sidebar")
        {
            Gesture = new(Key.S, KeyModifiers.Meta | KeyModifiers.Alt),
            Command = model.ToggleSidebarCommand,
        };
        viewMenu.Items.Add(sidebar);
        viewMenu.NeedsUpdate += (_, _) =>
            sidebar.Header = model.Workspace?.IsPaneOpen == true ? "Hide Sidebar" : "Show Sidebar";
        NativeMenu.SetMenu(
            window,
            new NativeMenu
            {
                Items =
                {
                    new NativeMenuItem("LazyTuiHub") { Menu = app },
                    new NativeMenuItem("View") { Menu = viewMenu },
                },
            }
        );
    }

    private void UpdateMenu(object? sender, EventArgs args)
    {
        while (viewMenu.Items.Count > 1)
            viewMenu.Items.RemoveAt(viewMenu.Items.Count - 1);
        if (model.Workspace is not { } workspace)
            return;
        viewMenu.Items.Add(new NativeMenuItemSeparator());
        foreach (var destination in workspace.Navigation)
            viewMenu.Items.Add(
                new NativeMenuItem(destination.Title)
                {
                    Command = new CommunityToolkit.Mvvm.Input.RelayCommand(() =>
                        workspace.SelectedDestination = destination
                    ),
                }
            );
    }

    private async void Closing(object? sender, WindowClosingEventArgs args)
    {
        if (stopped)
            return;
        args.Cancel = true;
        if (closing)
            return;
        closing = true;
        model.IsStopping = true;
        window.Title = "LazyTuiHub · Stopping background tasks…";
        await Task.Yield();
        try
        {
            await model.DisposeAsync();
            stopped = true;
            model.WorkspaceChanged -= UpdateMenu;
            window.Close();
        }
        catch (Exception error)
        {
            window.Title = "Could not stop: " + error.GetBaseException().Message;
            model.IsStopping = false;
            closing = false;
        }
    }
}
