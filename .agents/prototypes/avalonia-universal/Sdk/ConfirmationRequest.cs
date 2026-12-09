namespace AvaloniaUniversal.Sdk;

public sealed record ConfirmationRequest(
    string Title,
    string Message,
    string ConfirmText = "Delete",
    string CancelText = "Cancel"
);
