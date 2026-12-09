using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Input.TextInput;

namespace LazyTuiHub.UniversalUi;

internal static class TextInputComposition
{
    internal static bool IsComposing(Control? focused)
    {
        if (focused is null)
            return false;
        var request = new TextInputMethodClientRequestedEventArgs
        {
            RoutedEvent = InputElement.TextInputMethodClientRequestedEvent,
        };
        focused.RaiseEvent(request);
        return request.Client?.TextViewVisual is TextPresenter presenter
            && !string.IsNullOrEmpty(presenter.PreeditText);
    }
}
