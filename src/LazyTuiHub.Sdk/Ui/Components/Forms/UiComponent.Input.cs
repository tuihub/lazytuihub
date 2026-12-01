using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonDerivedType(typeof(UiInput), "input")]
[JsonDerivedType(typeof(UiPicker), "picker")]
[JsonDerivedType(typeof(UiToggle), "toggle")]
[JsonDerivedType(typeof(UiNumberInput), "numberInput")]
[JsonDerivedType(typeof(UiForm), "form")]
public abstract partial record UiComponent;
