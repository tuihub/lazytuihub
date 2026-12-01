using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonConverter(typeof(JsonStringEnumConverter<UiArrangement>))]
public enum UiArrangement
{
    Stack,
    Row,
    Grid,
    Wrap,
}
