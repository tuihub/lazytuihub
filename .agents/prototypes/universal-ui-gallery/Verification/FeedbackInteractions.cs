using Avalonia.Controls;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class FeedbackInteractions
{
    internal static async Task ToastAsync(Window window, ToastHostSample sample, List<VerificationCheck> checks)
    {
        var focused = InspectionInput.Named<Button>(window, "ShowToast");
        checks.Add(new("ToastHost displays real service notification", sample.Service.Notifications.Count > 0));
        await InspectionInput.RenderAsync();
        checks.Add(
            new("Toast does not steal focus", ReferenceEquals(window.FocusManager?.GetFocusedElement(), focused))
        );
        foreach (var notice in sample.Service.Notifications.ToArray())
            sample.Service.Dismiss(notice);
    }

    internal static async Task BannerAsync(Window window, StatusBannerSample sample, List<VerificationCheck> checks)
    {
        var banner = InspectionInput.Named<StatusBanner>(window, "StatusBannerPreview");
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(banner, "Action 操作"));
        checks.Add(
            new(
                "Banner command retains its parameter",
                string.Equals(sample.Result, "Action parameter: banner", StringComparison.Ordinal)
            )
        );
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(banner, banner.CloseButtonText));
        checks.Add(new("Closing banner updates the two-way IsOpen state", !sample.IsOpen));
    }
}
