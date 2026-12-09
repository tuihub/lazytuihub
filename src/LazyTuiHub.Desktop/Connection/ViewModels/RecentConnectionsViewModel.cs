using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class RecentConnectionsViewModel : ObservableObject
{
    private readonly RecentConnections store;
    private readonly Action<RecentConnection> select;

    public RecentConnectionsViewModel(RecentConnections store, Action<RecentConnection> select)
    {
        this.store = store;
        this.select = select;
        store.Items.CollectionChanged += ItemsChanged;
    }

    public ObservableCollection<RecentConnection> Items => store.Items;
    public bool HasItems => store.Items.Count > 0;

    [ObservableProperty]
    private string? errorMessage;

    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(HasItems));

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
