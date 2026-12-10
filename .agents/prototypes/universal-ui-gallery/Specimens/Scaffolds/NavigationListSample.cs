using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

internal sealed partial class NavigationListSample : ObservableObject
{
    public sealed record NavigationEntry(string Title, string Count)
    {
        public override string ToString() => Title;
    }

    public NavigationEntry[] Primary { get; } =
    [new("All items 全部", "18"), new("Unread 未读", "5"), new("Starred 收藏", "2")];

    public NavigationEntry[] Sources { get; } = [new("Design notes", "11"), new("Release log", "7")];

    [ObservableProperty]
    private object? selectedItem;

    [ObservableProperty]
    private string status = "选择任意分组项 / Pick an item across sections";

    public NavigationListSample() => SelectedItem = Primary[0];

    partial void OnSelectedItemChanged(object? value) =>
        Status = value is NavigationEntry entry ? "Selected: " + entry.Title : "Cleared";

    [RelayCommand]
    private void AddSource() => Status = "Header accessory invoked / 头部附加按钮已触发";

    [RelayCommand]
    private void ManageSources()
    {
        SelectedItem = null;
        Status = "Footer action invoked / 底部动作已触发";
    }
}
