using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaUniversal.Consumers;
using AvaloniaUniversal.Host;
using AvaloniaUniversal.Sample;

namespace AvaloniaUniversal.Measurement;

internal static class CompositionProbe
{
    internal static async Task<CompositionResult> RunAsync(
        ExperimentWindow window,
        string outputDir,
        CancellationToken token = default
    )
    {
        var model = window.SearchModel;
        var artifacts = new SceneArtifacts(window, model, "same-window", "composition", outputDir);
        Exception? error = null;
        try
        {
            window.ReturnToCollection();
            await Settle();
            await Type(Find<TextBox>("SearchInput"), "a");
            await Type(Find<TextBox>("ActiveTags.Input"), "Work");
            await PressKeyAsync(Key.Enter);
            await Type(Find<TextBox>("ActiveTags.Input"), "retained draft");
            var list = Find<ListBox>("ItemsList");
            var row = list.ContainerFromIndex(list.ItemCount - 1)
                ?? throw new InvalidOperationException("There is no visible row to select.");
            await Click(row);
            var expectedSelection = model.SelectedItem;
            var expectedTags = model.Tags.ToArray();
            artifacts.Check("initial selection came through the displayed list", expectedSelection is not null);
            await artifacts.CaptureAsync("00-before-design-switch", null, token);
            var designSelector = Find<ComboBox>("DesignChoice");
            await Click(designSelector);
            artifacts.Check("real design selector opens its dropdown", designSelector.IsDropDownOpen);
            await PressKeyAsync(Key.Home);
            await PressKeyAsync(Key.Enter);
            artifacts.Check(
                "keyboard selects a design through the real selector",
                Equals(designSelector.SelectedItem, "fluent"),
                "fluent",
                designSelector.SelectedItem
            );
            await artifacts.CaptureAsync("01-design-selected-by-keyboard", null, token);

            foreach (var design in new[] { "fluent", "material", "macos" })
            {
                window.SwitchDesign(design);
                await Settle();
                var selector = Find<ComboBox>("DesignChoice");
                artifacts.Check(
                    design + ": design choice has displayed bounds",
                    selector.Bounds.Width > 0 && selector.Bounds.Height > 0,
                    "nonzero displayed bounds",
                    selector.Bounds.ToString()
                );
                artifacts.Check(design + ": design choice has an actual template", selector.Template is not null);
                var displayedChoice = selector
                    .GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Where(text => text.IsEffectivelyVisible)
                    .Select(text => text.Text)
                    .ToArray();
                artifacts.Check(
                    design + ": selected design is actually rendered",
                    displayedChoice.Contains(design),
                    design,
                    displayedChoice
                );
                artifacts.Check(
                    design + ": the same VM remains installed",
                    ReferenceEquals(model, window.SearchModel) && ReferenceEquals(model, window.CurrentPage.Model)
                );
                artifacts.Check(
                    design + ": search value survives",
                    model.SearchText == "a" && Find<TextBox>("SearchInput").Text == "a",
                    "a",
                    Find<TextBox>("SearchInput").Text
                );
                artifacts.Check(
                    design + ": pending token draft survives",
                    model.TagText == "retained draft" && Find<TextBox>("ActiveTags.Input").Text == "retained draft",
                    "retained draft",
                    Find<TextBox>("ActiveTags.Input").Text
                );
                artifacts.Check(
                    design + ": token data survives",
                    model.Tags.SequenceEqual(expectedTags),
                    expectedTags,
                    model.Tags.ToArray()
                );
                artifacts.Check(
                    design + ": selection survives through the native list",
                    ReferenceEquals(model.SelectedItem, expectedSelection)
                        && ReferenceEquals(Find<ListBox>("ItemsList").SelectedItem, expectedSelection),
                    expectedSelection?.Id,
                    model.SelectedItem?.Id
                );
                await artifacts.CaptureAsync("design-" + design, null, token);
            }

            window.ShowPreset();
            await Settle();
            var preset = (ExportPreset)window.CurrentPage.Model;
            var editor = Find<TextBox>("name");
            await Type(editor, "");
            var apply = Find<Control>("apply-preset");
            artifacts.Check(
                "empty preset name disables the actual action",
                string.IsNullOrEmpty(preset.PresetName) && !apply.IsEffectivelyEnabled,
                false,
                apply.IsEffectivelyEnabled
            );
            await artifacts.CaptureAsync("preset-00-empty", null, token);
            await Type(editor, "Shared preset");
            artifacts.Check("editing enables the actual action", apply.IsEffectivelyEnabled);
            var metadata = Find<ToggleSwitch>("metadata");
            await ReachWithTab(metadata);
            await PressKeyAsync(Key.Space);
            await Click(apply);
            var applied = preset.Applied;
            artifacts.Check(
                "Apply runs the declared command with actual field values",
                applied is { Name: "Shared preset", MetadataIncluded: false },
                "Shared preset / metadata omitted",
                applied
            );
            await artifacts.CaptureAsync("preset-01-applied", null, token);
            await Type(editor, "Unapplied draft");
            await ReachWithTab(metadata);
            await PressKeyAsync(Key.Space);
            artifacts.Check(
                "an applied snapshot stays independent of edits",
                ReferenceEquals(applied, preset.Applied)
                    && preset.Applied is { Name: "Shared preset", MetadataIncluded: false },
                applied,
                preset.Applied
            );
            artifacts.Check("editing kept the real editor instance", ReferenceEquals(editor, Find<TextBox>("name")));
            await artifacts.CaptureAsync("preset-02-draft", null, token);
            await Click(editor);
            await PressKeyAsync(Key.Enter);
            artifacts.Check(
                "Enter submits through the native field",
                preset.Applied is { Name: "Unapplied draft", MetadataIncluded: true },
                "Unapplied draft / metadata included",
                preset.Applied
            );
            artifacts.Check("keyboard submit preserves editing focus", editor.IsKeyboardFocusWithin);
            await artifacts.CaptureAsync("preset-03-submitted", null, token);
            await Click(Find<Button>("BackToCollection"));
            artifacts.Check("return uses the same collection VM", ReferenceEquals(model, window.CurrentPage.Model));
            artifacts.Check(
                "return preserves pending inputs",
                Find<TextBox>("SearchInput").Text == "a" && Find<TextBox>("ActiveTags.Input").Text == "retained draft"
            );
            artifacts.Check(
                "return preserves selection",
                ReferenceEquals(Find<ListBox>("ItemsList").SelectedItem, expectedSelection)
            );
            await artifacts.CaptureAsync("collection-after-return", null, token);
        }
        catch (Exception exception)
        {
            error = exception;
            try
            {
                await artifacts.CaptureAsync("failure", null, token);
            }
            catch (Exception captureError)
            {
                error = new AggregateException(exception, captureError);
            }
        }
        var result = await artifacts.FinishAsync(error, CancellationToken.None);
        return new(result.Passed, result.OutputDirectory, result.CheckCount, result.Error);

        T Find<T>(string name)
            where T : Control => window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

        async Task Settle()
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background, token);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.UpdateLayout();
        }

        async Task Click(Control target)
        {
            var top = TopLevel.GetTopLevel(target)
                ?? throw new InvalidOperationException("The target is not displayed.");
            var point = target.TranslatePoint(new(target.Bounds.Width / 2, target.Bounds.Height / 2), top)
                ?? throw new InvalidOperationException("The target has no displayed bounds.");
            if (
                !target.IsEffectivelyEnabled
                || top.InputHitTest(point) is not Visual hit
                || !hit.GetSelfAndVisualAncestors().Contains(target)
            )
                throw new InvalidOperationException("The target is not hittable: " + target.Name);
            artifacts.Trace("pointer click", top, target);
            top.MouseMove(point);
            top.MouseDown(point, MouseButton.Left);
            top.MouseUp(point, MouseButton.Left);
            await Settle();
        }

        async Task Type(TextBox target, string value)
        {
            await Click(target);
            target.SelectAll();
            artifacts.Trace("SelectAll setup followed by native text/key event", window, target);
            if (value.Length == 0)
                await PressKeyAsync(Key.Back);
            else
                window.KeyTextInput(value);
            await Settle();
        }

        async Task ReachWithTab(Control target)
        {
            var visited = new HashSet<IInputElement>(ReferenceEqualityComparer.Instance);
            while (!target.IsKeyboardFocusWithin)
            {
                var current = window.FocusManager?.GetFocusedElement();
                if (current is not null && !visited.Add(current))
                    throw new InvalidOperationException("Keyboard navigation could not reach " + target.Name);
                await PressKeyAsync(Key.Tab);
                if (current is null && window.FocusManager?.GetFocusedElement() is null)
                    throw new InvalidOperationException("Keyboard navigation did not establish focus.");
            }
            artifacts.Check(target.Name + ": reached by actual Tab navigation", target.IsKeyboardFocusWithin);
        }

        async Task PressKeyAsync(Key key)
        {
            artifacts.Trace("key " + key, window);
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            await Settle();
        }
    }
}
