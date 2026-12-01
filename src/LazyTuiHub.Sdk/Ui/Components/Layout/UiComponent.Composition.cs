using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonDerivedType(typeof(UiDivider), "divider")]
[JsonDerivedType(typeof(UiFrame), "frame")]
[JsonDerivedType(typeof(UiGroup), "group")]
[JsonDerivedType(typeof(UiCard), "card")]
[JsonDerivedType(typeof(UiDisclosure), "disclosure")]
[JsonDerivedType(typeof(UiPopover), "popover")]
public abstract partial record UiComponent;
