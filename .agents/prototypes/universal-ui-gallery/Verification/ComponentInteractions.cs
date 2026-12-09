using Avalonia.Controls;
using LazyTuiHub.UniversalUi.Gallery.Catalog;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Collections;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Inputs;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class ComponentInteractions
{
    internal static async Task PrepareAsync(Window window, GalleryEntry entry)
    {
        if (entry.Sample is DrawerFormScaffoldSample form && !form.IsOpen)
            await InspectionInput.ActivateAsync(window, InspectionInput.Named<Button>(window, "OpenForm"));
        if (entry.Sample is ToastHostSample toast)
        {
            foreach (var old in toast.Service.Notifications.ToArray())
                toast.Service.Dismiss(old);
            await InspectionInput.ActivateAsync(window, InspectionInput.Named<Button>(window, "ShowToast"));
        }
        if (entry.Sample is StatusBannerSample banner)
            banner.IsOpen = true;
        if (entry.Sample is RemoteImageSample image)
        {
            image.ShowFailure = false;
            await InspectionInput.WaitAsync(
                () =>
                    InspectionInput.Named<RemoteImage>(window, "RemoteImagePreview").LoadState == ImageLoadState.Loaded,
                "Bundled image did not load."
            );
        }
        await InspectionInput.RenderAsync();
    }

    internal static Task RunAsync(
        Window window,
        GalleryEntry entry,
        InspectionArtifacts artifacts,
        string name,
        List<VerificationCheck> checks
    ) =>
        entry.Sample switch
        {
            SearchFieldSample sample => InputInteractions.SearchAsync(window, sample, checks),
            TokenFieldSample sample => InputInteractions.TokensAsync(window, sample, checks),
            ConfirmationSample sample => ActionInteractions.ConfirmAsync(window, sample, artifacts, name, checks),
            CommandBarSample sample => ActionInteractions.CommandBarAsync(window, sample, checks),
            ActionButtonSample sample => ActionInteractions.ButtonAsync(window, sample, checks),
            WorkspaceScaffoldSample sample => ScaffoldInteractions.WorkspaceAsync(
                window,
                sample,
                artifacts,
                name,
                checks
            ),
            DrawerFormScaffoldSample sample => ScaffoldInteractions.FormAsync(window, sample, checks),
            AppShellScaffoldSample sample => ScaffoldInteractions.ShellAsync(window, sample, checks),
            PageScaffoldSample sample => ScaffoldInteractions.PageAsync(window, sample, checks),
            RemoteImageSample sample => PresentationInteractions.ImageAsync(window, sample, artifacts, name, checks),
            InteractiveCardSample sample => PresentationInteractions.CardAsync(window, sample, checks),
            AutoHeightGridLayoutSample sample => PresentationInteractions.GridAsync(window, sample, checks),
            ToastHostSample sample => FeedbackInteractions.ToastAsync(window, sample, checks),
            StatusBannerSample sample => FeedbackInteractions.BannerAsync(window, sample, checks),
            _ => Task.CompletedTask,
        };
}
