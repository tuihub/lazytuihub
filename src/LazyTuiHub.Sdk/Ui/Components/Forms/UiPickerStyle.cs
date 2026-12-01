using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonConverter(typeof(JsonStringEnumConverter<UiPickerStyle>))]
public enum UiPickerStyle
{
    Menu,
    Radio,
    Segmented,
}
