namespace LazyTuiHub.Sdk.Ui;

public sealed record UiNumberInput(
    string Id,
    string Title,
    double Value,
    double Minimum,
    double Maximum,
    double Step = 1,
    bool Stepper = false
) : UiComponent;
