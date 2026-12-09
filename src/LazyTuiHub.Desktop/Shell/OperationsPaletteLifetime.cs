using Avalonia.Controls;
using Avalonia.Input;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Desktop.Settings.Developer;

namespace LazyTuiHub.Desktop;

internal sealed class OperationsPaletteLifetime
{
    private readonly Window window;
    private readonly OperationsRunnerViewModel model;
    private bool closing;
    private bool stopped;

    internal OperationsPaletteLifetime(Window window, OperationsRunnerViewModel model)
    {
        this.window = window;
        this.model = model;
        window.KeyBindings.Add(new() { Gesture = new(Key.Escape), Command = new RelayCommand(window.Close) });
        if (OperatingSystem.IsMacOS())
            window.KeyBindings.Add(
                new() { Gesture = new(Key.OemPeriod, KeyModifiers.Meta), Command = new RelayCommand(window.Close) }
            );
        window.Closing += Closing;
    }

    private async void Closing(object? sender, WindowClosingEventArgs args)
    {
        if (stopped || !model.RunCommand.IsRunning)
            return;
        args.Cancel = true;
        if (closing)
            return;
        closing = true;
        model.RunCommand.Cancel();
        window.Title = "Stopping operation…";
        await Task.Yield();
        try
        {
            if (model.RunCommand.ExecutionTask is { } execution)
                await execution;
        }
        catch (Exception error)
        {
            model.ErrorMessage = error.GetBaseException().Message;
        }
        finally
        {
            stopped = true;
            window.Close();
        }
    }
}
