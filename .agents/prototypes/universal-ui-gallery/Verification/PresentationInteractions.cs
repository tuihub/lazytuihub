using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Collections;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class PresentationInteractions
{
    internal static async Task ImageAsync(
        Window window,
        RemoteImageSample sample,
        InspectionArtifacts artifacts,
        string name,
        List<VerificationCheck> checks
    )
    {
        var image = InspectionInput.Named<RemoteImage>(window, "RemoteImagePreview");
        checks.Add(new("Bundled image actually loaded", image.HasImage && image.LoadState == ImageLoadState.Loaded));
        sample.ShowFailure = true;
        await InspectionInput.WaitAsync(
            () => image.LoadState == ImageLoadState.Failed,
            "Missing bundled source did not reach Failed."
        );
        checks.Add(new("Failure exposes placeholder and error", !image.HasImage && image.Error is not null));
        artifacts.Save(window, name + "-missing");
    }

    internal static async Task CardAsync(Window window, InteractiveCardSample sample, List<VerificationCheck> checks)
    {
        var card = InspectionInput.Named<InteractiveCard>(window, "InteractivePreview");
        var previous = sample.IsSelected;
        await InspectionInput.ActivateAsync(window, card);
        checks.Add(
            new(
                "Keyboard activation updates selected state",
                sample.IsSelected != previous && card.IsSelected == sample.IsSelected
            )
        );
    }

    internal static async Task GridAsync(
        Window window,
        AutoHeightGridLayoutSample sample,
        List<VerificationCheck> checks
    )
    {
        var repeater = InspectionInput.Named<ItemsRepeater>(window, "AutoHeightGridPreview");
        repeater.GetVisualAncestors().OfType<ScrollViewer>().First().ScrollToHome();
        repeater.UpdateLayout();
        await InspectionInput.WaitAsync(
            () => ActualCard(window, repeater, 0) is not null,
            "The first collection card was not arranged on screen."
        );
        var first = ActualCard(window, repeater, 0)!;
        if (!first.Focus(NavigationMethod.Tab))
            throw new InvalidOperationException("The first realized card cannot receive focus.");
        var rowSizes = repeater
            .GetVisualChildren()
            .OfType<Control>()
            .Where(item => repeater.GetElementIndex(item) >= 0 && item.Bounds.Width > 0 && item.Bounds.X >= 0)
            .GroupBy(item => item.Bounds.Y)
            .Select(row => row.Count())
            .ToArray();
        var columns = rowSizes.Max();
        InspectionInput.Press(window, Key.Right);
        if (!await ExpectFocusAsync(window, repeater, 1, "Right reaches actual index 1", checks))
            return;
        InspectionInput.Press(window, Key.Space);
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Space invokes the real card command",
                string.Equals(sample.Result, "Activated: " + sample.Items[1], StringComparison.Ordinal)
            )
        );
        InspectionInput.Press(window, Key.Left);
        if (!await ExpectFocusAsync(window, repeater, 0, "Left returns to visible first card", checks))
            return;
        var target = 0;
        while (target + columns < sample.Items.Length)
        {
            target += columns;
            InspectionInput.Press(window, Key.Down);
            if (
                !await ExpectFocusAsync(
                    window,
                    repeater,
                    target,
                    "Down follows actual rows across the viewport",
                    checks
                )
            )
                return;
        }
        checks.Add(
            new(
                "Directional navigation actually scrolls the collection",
                repeater.GetVisualAncestors().OfType<ScrollViewer>().First().Offset.Y > 0
            )
        );
        InspectionInput.Press(window, Key.Enter);
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Enter invokes the real card command",
                string.Equals(sample.Result, "Activated: " + sample.Items[target], StringComparison.Ordinal)
            )
        );
        while (target >= columns)
        {
            target -= columns;
            InspectionInput.Press(window, Key.Up);
            if (
                !await ExpectFocusAsync(window, repeater, target, "Up returns across the viewport to first row", checks)
            )
                return;
        }
    }

    private static async Task<bool> ExpectFocusAsync(
        Window window,
        ItemsRepeater repeater,
        int index,
        string label,
        List<VerificationCheck> checks
    )
    {
        try
        {
            await InspectionInput.WaitAsync(
                () =>
                    ActualCard(window, repeater, index) is { } card
                    && ReferenceEquals(window.FocusManager?.GetFocusedElement(), card),
                label
            );
        }
        catch (TimeoutException failure)
        {
            var focused = window.FocusManager?.GetFocusedElement() as Control;
            checks.Add(
                new(
                    label + ": " + failure.Message,
                    false,
                    index,
                    new
                    {
                        focusType = focused?.GetType().Name,
                        focused?.Bounds,
                        offset = repeater.GetVisualAncestors().OfType<ScrollViewer>().First().Offset,
                        realized = repeater
                            .GetVisualChildren()
                            .OfType<Control>()
                            .Select(item => new { index = repeater.GetElementIndex(item), item.Bounds })
                            .ToArray(),
                    }
                )
            );
            return false;
        }
        CheckFocus(window, repeater, index, label, checks);
        return true;
    }

    private static void CheckFocus(
        Window window,
        ItemsRepeater repeater,
        int expectedIndex,
        string label,
        List<VerificationCheck> checks
    )
    {
        var expected = ActualCard(window, repeater, expectedIndex);
        var focused = window.FocusManager?.GetFocusedElement() as Control;
        checks.Add(
            new(
                label,
                expected is not null && ReferenceEquals(focused, expected),
                expectedIndex,
                new
                {
                    focusType = focused?.GetType().Name,
                    focused?.Bounds,
                    visible = focused is not null && OnScreen(window, focused),
                }
            )
        );
    }

    private static InteractiveCard? ActualCard(Window window, ItemsRepeater repeater, int index) =>
        repeater
            .GetVisualChildren()
            .OfType<Control>()
            .Where(item => repeater.GetElementIndex(item) == index)
            .SelectMany(item =>
                item is InteractiveCard card ? new[] { card } : item.GetVisualDescendants().OfType<InteractiveCard>()
            )
            .FirstOrDefault(card => OnScreen(window, card));

    private static bool OnScreen(Window window, Control target)
    {
        if (
            !target.IsEffectivelyVisible
            || target.Bounds.Width <= 0
            || target.Bounds.Height <= 0
            || target.TranslatePoint(default, window) is not { } point
        )
            return false;
        var visible = new Rect(point, target.Bounds.Size).Intersect(new Rect(window.ClientSize));
        foreach (var ancestor in target.GetVisualAncestors().Where(ancestor => ancestor.ClipToBounds))
        {
            if (ancestor.TranslatePoint(default, window) is { } origin)
                visible = visible.Intersect(new Rect(origin, ancestor.Bounds.Size));
        }
        return visible.Width > 0
            && visible.Height > 0
            && window.InputHitTest(visible.Center) is Visual hit
            && hit.GetSelfAndVisualAncestors().Contains(target);
    }
}
