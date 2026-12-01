using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonConverter(typeof(JsonStringEnumConverter<UiTabStyle>))]
public enum UiTabStyle
{
    Panels,
    Strip,
}
