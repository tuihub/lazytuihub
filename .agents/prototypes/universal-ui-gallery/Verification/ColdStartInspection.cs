using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi.Gallery.Navigation;
using LazyTuiHub.UniversalUi.Gallery.Views;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class ColdStartInspection
{
    private const int GroupCount = 6;

    internal static async Task<IReadOnlyList<VerificationCheck>> RunAsync(
        Window window,
        GalleryViewModel model,
        GalleryOptions options,
        InspectionArtifacts artifacts
    )
    {
        var checks = new List<VerificationCheck>
        {
            new(
                "Cold-start resolved design installed",
                UniversalStyles.GetDesign(window) == UniversalStyles.ResolveDesign(options.Design)
            ),
            new(
                "Six catalogue groups",
                model
                    .Entries.Where(entry => !entry.IsCategory)
                    .Select(entry => entry.Group)
                    .Distinct(StringComparer.Ordinal)
                    .Count() == GroupCount
            ),
        };
        var motion = InspectionInput.Named<CheckBox>(window, "GalleryReducedMotion");
        var before = model.ReducedMotion;
        await InspectionInput.ClickAsync(motion);
        checks.Add(
            new(
                "Reduce Motion is live",
                model.ReducedMotion != before && (!model.ReducedMotion || UniversalMotion.Reduced)
            )
        );
        await InspectionInput.ClickAsync(motion);
        model.SelectedEntry = model.Entries.First(entry => !entry.IsCategory);
        await InspectionInput.RenderAsync();
        var source = window.GetVisualDescendants().OfType<SourcePanel>().Single();
        var expander = source.GetVisualDescendants().OfType<Expander>().Single();
        await InspectionInput.ClickAsync(expander);
        checks.Add(
            new(
                "Actual compiled AXAML calling source is reachable",
                expander.IsExpanded
                    && source
                        .GetVisualDescendants()
                        .OfType<TextBox>()
                        .Any(box =>
                            box.IsEffectivelyVisible
                            && box.Text?.Contains("<UserControl", StringComparison.Ordinal) == true
                        )
            )
        );
        artifacts.Save(window, "01-actual-source");
        expander.SetCurrentValue(Expander.IsExpandedProperty, false);
        return checks;
    }
}
