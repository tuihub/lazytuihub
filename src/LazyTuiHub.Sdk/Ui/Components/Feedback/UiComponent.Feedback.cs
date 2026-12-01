using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonDerivedType(typeof(UiBadge), "badge")]
[JsonDerivedType(typeof(UiNotice), "notice")]
[JsonDerivedType(typeof(UiEmptyState), "emptyState")]
[JsonDerivedType(typeof(UiProgress), "progress")]
[JsonDerivedType(typeof(UiToast), "toast")]
public abstract partial record UiComponent;
