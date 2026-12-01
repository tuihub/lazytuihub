using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonDerivedType(typeof(UiArticle), "article")]
[JsonDerivedType(typeof(UiText), "text")]
[JsonDerivedType(typeof(UiButton), "button")]
[JsonDerivedType(typeof(UiMenu), "menu")]
[JsonDerivedType(typeof(UiActionGroup), "actionGroup")]
[JsonDerivedType(typeof(UiCode), "code")]
public abstract partial record UiComponent
{
    protected virtual IEnumerable<UiComponent> NestedComponents() => [];

    public IEnumerable<UiComponent> DescendantsAndSelf()
    {
        yield return this;
        foreach (var descendant in NestedComponents().SelectMany(child => child.DescendantsAndSelf()))
            yield return descendant;
    }
}
