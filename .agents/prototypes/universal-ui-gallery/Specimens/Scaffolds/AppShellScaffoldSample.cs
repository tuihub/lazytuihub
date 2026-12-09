using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

internal sealed partial class AppShellScaffoldSample : ObservableObject
{
    private readonly NavigationChoice[] shortList =
    [
        new("Overview 概览", UniversalSymbol.Info),
        new("Collection 集合", UniversalSymbol.ListView),
        new("Activity 动态", UniversalSymbol.Refresh),
    ];
    private readonly NavigationChoice[] extra =
    [
        new("Details 详情", UniversalSymbol.Filter),
        new("History 历史", UniversalSymbol.Storage),
        new("Tools 工具", UniversalSymbol.Terminal),
    ];
    public NavigationChoice[] Footer { get; } = [new("Settings 设置", UniversalSymbol.Settings)];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Destinations))]
    private bool manyDestinations;

    [ObservableProperty]
    private bool isPaneOpen;

    [ObservableProperty]
    private bool showBanner = true;

    [ObservableProperty]
    private NavigationChoice selected;

    [ObservableProperty]
    private string draft = "切换导航和窗口档位时保留这份草稿。This draft survives navigation and resizing.";
    public IEnumerable<NavigationChoice> Destinations => ManyDestinations ? shortList.Concat(extra) : shortList;

    [ObservableProperty]
    private string accessoryResult = "Ready 就绪";

    [RelayCommand]
    private void Accessory() => AccessoryResult = "Accessory invoked 附加动作已执行";

    public AppShellScaffoldSample() => selected = shortList[0];
}
