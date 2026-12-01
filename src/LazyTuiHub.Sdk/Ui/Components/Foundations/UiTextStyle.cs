using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonConverter(typeof(JsonStringEnumConverter<UiTextStyle>))]
public enum UiTextStyle
{
    Body,
    Title,
    Heading,
    Number,
    Caption,
    Positive,
    Warning,
    Danger,
    Accent,
}
