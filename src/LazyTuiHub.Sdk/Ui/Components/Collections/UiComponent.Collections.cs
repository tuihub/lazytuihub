using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonDerivedType(typeof(UiTable), "table")]
[JsonDerivedType(typeof(UiList), "list")]
[JsonDerivedType(typeof(UiPoster), "poster")]
[JsonDerivedType(typeof(UiRecordCard), "recordCard")]
[JsonDerivedType(typeof(UiDescriptionList), "descriptionList")]
public abstract partial record UiComponent;
