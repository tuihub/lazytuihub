using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonConverter(typeof(JsonStringEnumConverter<UiNoticeTone>))]
public enum UiNoticeTone
{
    Information,
    Success,
    Warning,
    Error,
}
