using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class RecentConnectionsViewModel(RecentConnections store, Action<RecentConnection> select)
    : ObservableObject
{
    public ObservableCollection<RecentConnection> Items => store.Items;

    [ObservableProperty]
    private string? errorMessage;

    [RelayCommand]
    private void Use(RecentConnection recent) => select(recent);

    [RelayCommand]
    private void Remove(RecentConnection recent)
    {
        ErrorMessage = null;
        try
        {
            store.Remove(recent);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"Could not save recent connections: {error.Message}";
        }
    }
}
