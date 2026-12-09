using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LazyTuiHub.Tests.UniversalUi;

internal sealed class InputState : INotifyPropertyChanged
{
    private string query = "initial query";
    private string? error;

    public string Query
    {
        get => query;
        set => Set(ref query, value);
    }

    public string? Error
    {
        get => error;
        set => Set(ref error, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        PropertyChanged?.Invoke(this, new(name));
    }
}
