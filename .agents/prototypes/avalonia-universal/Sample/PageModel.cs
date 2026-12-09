using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace AvaloniaUniversal.Sample;

public sealed class PageModel : INotifyPropertyChanged
{
    private readonly PageCommand clearSearch;
    private readonly PageCommand addTag;
    private readonly PageCommand removeTag;
    private readonly PageCommand deleteItem;
    private string searchText = "";
    private string tagText = "";
    private CatalogItem? selectedItem;

    public PageModel()
    {
        clearSearch = new(_ => SearchText = "", _ => SearchText.Length > 0);
        addTag = new(
            _ =>
            {
                var tag = TagText.Trim();
                if (!Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                    Tags.Add(tag);
                TagText = "";
            },
            _ => !string.IsNullOrWhiteSpace(TagText)
        );
        removeTag = new(
            parameter => Tags.Remove((string)parameter!),
            parameter => parameter is string tag && Tags.Contains(tag)
        );
        deleteItem = new(
            parameter => Items.Remove((CatalogItem)parameter!),
            parameter => parameter is CatalogItem target && Items.Contains(target)
        );
        Items.CollectionChanged += (_, _) => RefreshItems();
        Tags.CollectionChanged += (_, _) => RefreshItems();
        RefreshItems();
    }

    public ObservableCollection<CatalogItem> Items { get; } =
    [new("alpha", "Alpha", ["Work"]), new("beta", "Beta", ["Personal"]), new("gamma", "Gamma", ["Work", "Review"])];

    public ObservableCollection<CatalogItem> VisibleItems { get; } = [];
    public ObservableCollection<string> Tags { get; } = [];
    public ICommand ClearSearchCommand => clearSearch;
    public ICommand AddTagCommand => addTag;
    public ICommand RemoveTagCommand => removeTag;
    public ICommand DeleteItemCommand => deleteItem;
    public string ResultSummary => $"{VisibleItems.Count} of {Items.Count} items";
    public bool HasResults => VisibleItems.Count > 0;

    public string SearchText
    {
        get => searchText;
        set
        {
            if (Set(ref searchText, value))
            {
                clearSearch.Changed();
                RefreshItems();
            }
        }
    }

    public string TagText
    {
        get => tagText;
        set
        {
            if (Set(ref tagText, value))
                addTag.Changed();
        }
    }

    public CatalogItem? SelectedItem
    {
        get => selectedItem;
        set
        {
            if (Set(ref selectedItem, value))
                deleteItem.Changed();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void RefreshItems()
    {
        var matches = Items
            .Where(item =>
                item.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                && Tags.All(tag => item.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            )
            .ToArray();
        for (var index = VisibleItems.Count - 1; index >= 0; index--)
            if (!matches.Contains(VisibleItems[index]))
                VisibleItems.RemoveAt(index);
        for (var index = 0; index < matches.Length; index++)
        {
            var existing = VisibleItems.IndexOf(matches[index]);
            if (existing < 0)
                VisibleItems.Insert(index, matches[index]);
            else if (existing != index)
                VisibleItems.Move(existing, index);
        }
        if (SelectedItem is not null && !VisibleItems.Contains(SelectedItem))
            SelectedItem = null;
        removeTag.Changed();
        deleteItem.Changed();
        Notify(nameof(ResultSummary));
        Notify(nameof(HasResults));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Notify(property);
        return true;
    }

    private void Notify([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new(property));

    private sealed class PageCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

        public void Execute(object? parameter)
        {
            if (CanExecute(parameter))
                execute(parameter);
        }

        public void Changed() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
