using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Sample;

public sealed class SearchPage : IPrototypePage
{
    private readonly PageModel model = new();
    public object Model => model;

    public UiPage Build() =>
        new(
            "collection-browser",
            "Collection browser",
            [
                new UiGroup(
                    "find-items",
                    "Find items",
                    [
                        new UiField(
                            "SearchInput",
                            "Search items",
                            TwoWay(nameof(PageModel.SearchText)),
                            FieldMeaning.Search,
                            Clear: model.ClearSearchCommand
                        ),
                        new UiTags(
                            "ActiveTags",
                            "Filter labels",
                            TwoWay(nameof(PageModel.TagText)),
                            model.Tags,
                            model.AddTagCommand,
                            model.RemoveTagCommand
                        ),
                        new UiText("ResultSummary", new Binding(nameof(PageModel.ResultSummary)), TextMeaning.Status),
                    ]
                ),
                new UiGroup(
                    "collection",
                    "Items",
                    [
                        new UiList(
                            "ItemsList",
                            "Items",
                            model.VisibleItems,
                            TwoWay(nameof(PageModel.SelectedItem)),
                            ItemTemplate: new FuncDataTemplate<CatalogItem>(
                                (item, _) => new TextBlock { Text = item?.Title }
                            )
                        ),
                        new UiActions(
                            "item-actions",
                            [
                                new(
                                    "DeleteItem",
                                    "Delete selected item",
                                    model.DeleteItemCommand,
                                    ActionMeaning.DeletePermanently,
                                    Parameter: new Binding(nameof(PageModel.SelectedItem)) { Source = model },
                                    Confirmation: target =>
                                        new(
                                            "Delete item?",
                                            $"Remove “{((CatalogItem)target!).Title}” from this collection?"
                                        )
                                ),
                            ]
                        ),
                    ]
                ),
            ]
        );

    private static Binding TwoWay(string property) =>
        new(property) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged };
}
