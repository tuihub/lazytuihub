using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonConverter(typeof(JsonStringEnumConverter<UiAlignment>))]
public enum UiAlignment
{
    Leading,
    Center,
    Trailing,
}
