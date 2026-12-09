using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class ScaffoldInteractions
{
    private const double MediumWidth = 600;
    private const double ExpandedWidth = 840;
    private const double LargeWidth = 1200;

    internal static async Task WorkspaceAsync(
        Window window,
        WorkspaceScaffoldSample sample,
        InspectionArtifacts artifacts,
        string name,
        List<VerificationCheck> checks
    )
    {
        var workspace = InspectionInput.Named<WorkspaceScaffold>(window, "WorkspacePreview");
        var inspect = InspectionInput.Named<Button>(window, "WorkspaceInspect");
        await InspectionInput.ActivateAsync(window, inspect);
        checks.Add(new("Inspector opens", sample.IsInspectorOpen));
        artifacts.Save(window, name + "-inspector");
        if (workspace.SizeClass is WindowSizeClass.Compact or WindowSizeClass.Medium)
        {
            InspectionInput.Press(window, Key.Escape);
            await InspectionInput.WaitAsync(
                () => !sample.IsInspectorOpen,
                "Escape did not return from compact inspector."
            );
            checks.Add(
                new("Inspector back restores focus", ReferenceEquals(window.FocusManager?.GetFocusedElement(), inspect))
            );
        }
        else
            sample.IsInspectorOpen = false;
        await InspectionInput.RenderAsync();
        var open = InspectionInput.Named<Button>(window, "WorkspaceOpenDrawer");
        await InspectionInput.ActivateAsync(window, open);
        var editor = InspectionInput.Named<TextBox>(window, "WorkspaceDrawerEditor");
        await InspectionInput.TypeAsync(window, editor, "Preserved drawer 草稿");
        artifacts.Save(window, name + "-drawer");
        InspectionInput.Press(window, Key.Escape);
        await InspectionInput.WaitAsync(() => !sample.IsDrawerOpen, "Escape did not close the drawer.");
        checks.Add(
            new(
                "Drawer close preserves draft",
                string.Equals(sample.DrawerDraft, "Preserved drawer 草稿", StringComparison.Ordinal),
                "Preserved drawer 草稿",
                new
                {
                    model = sample.DrawerDraft,
                    editor.Text,
                    dataContext = editor.DataContext?.GetType().Name,
                }
            )
        );
        checks.Add(new("Drawer close restores focus", ReferenceEquals(window.FocusManager?.GetFocusedElement(), open)));
        sample.IsBusy = true;
        await InspectionInput.ActivateAsync(window, open);
        InspectionInput.Press(window, Key.Escape);
        await InspectionInput.RenderAsync();
        checks.Add(new("Busy drawer rejects Escape", sample.IsDrawerOpen));
        sample.IsBusy = false;
        InspectionInput.Press(window, Key.Escape);
        await InspectionInput.WaitAsync(() => !sample.IsDrawerOpen, "Drawer did not close after busy cleared.");
    }

    internal static async Task FormAsync(Window window, DrawerFormScaffoldSample sample, List<VerificationCheck> checks)
    {
        var editor = InspectionInput.Named<TextBox>(window, "FormName");
        await InspectionInput.TypeAsync(window, editor, "");
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(window, "Apply 应用"));
        checks.Add(
            new(
                "Invalid submit keeps the form and draft",
                sample.IsOpen && !string.IsNullOrEmpty(sample.NameError) && string.IsNullOrEmpty(sample.Name),
                "Open form, empty name, validation error",
                new
                {
                    sample.IsOpen,
                    model = sample.Name,
                    sample.NameError,
                    editor.Text,
                    dataContext = editor.DataContext?.GetType().Name,
                }
            )
        );
        await InspectionInput.TypeAsync(window, editor, "Preserved form 表单");
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(window, "Cancel 取消"));
        await InspectionInput.WaitAsync(() => !sample.IsOpen, "Form cancel did not close the drawer.");
        var open = InspectionInput.Named<Button>(window, "OpenForm");
        checks.Add(
            new("Form cancel restores origin focus", ReferenceEquals(window.FocusManager?.GetFocusedElement(), open))
        );
        await InspectionInput.ActivateAsync(window, open);
        checks.Add(
            new(
                "Reopen keeps the same editor and draft",
                ReferenceEquals(editor, InspectionInput.Named<TextBox>(window, "FormName"))
                    && string.Equals(sample.Name, "Preserved form 表单", StringComparison.Ordinal)
            )
        );
        InspectionInput.Press(window, Key.Escape);
        await InspectionInput.WaitAsync(() => !sample.IsOpen, "Form Escape did not close.");
    }

    internal static async Task ShellAsync(Window window, AppShellScaffoldSample sample, List<VerificationCheck> checks)
    {
        var shell = InspectionInput.Named<AppShellScaffold>(window, "AppShellPreview");
        checks.Add(
            new(
                "Nested scaffold shares the actual window size class",
                shell.SizeClass == ExpectedClass(window.ClientSize.Width),
                ExpectedClass(window.ClientSize.Width).ToString(),
                shell.SizeClass.ToString()
            )
        );
        sample.ManyDestinations = true;
        await InspectionInput.RenderAsync();
        var design = UniversalStyles.GetDesign(shell);
        var overlay = design switch
        {
            UniversalDesign.Fluent => shell.SizeClass < WindowSizeClass.Large,
            UniversalDesign.MacOS => shell.SizeClass < WindowSizeClass.Expanded,
            _ => shell.SizeClass == WindowSizeClass.Compact,
        };
        if (overlay)
        {
            var toggle = shell
                .GetVisualDescendants()
                .OfType<Button>()
                .First(button =>
                    button.IsEffectivelyVisible
                    && ToolTip.GetTip(button) is string tip
                    && !string.IsNullOrEmpty(tip)
                    && string.Equals(InspectionInput.AccessibleName(button), tip, StringComparison.Ordinal)
                );
            await InspectionInput.ActivateAsync(window, toggle);
            await InspectionInput.WaitAsync(() => sample.IsPaneOpen, "App navigation did not open.");
            InspectionInput.Press(window, Key.Escape);
            await InspectionInput.WaitAsync(
                () => !sample.IsPaneOpen,
                "Escape did not close the app navigation overlay."
            );
            checks.Add(
                new(
                    "App navigation closes with Escape and restores focus",
                    ReferenceEquals(window.FocusManager?.GetFocusedElement(), toggle)
                )
            );
        }
        var accessory = shell
            .GetVisualDescendants()
            .OfType<Button>()
            .Single(button =>
                button.IsEffectivelyVisible
                && (
                    string.Equals(button.Name, "AppShellAccessory", StringComparison.Ordinal)
                    || string.Equals(button.Name, "AppShellCompactAccessory", StringComparison.Ordinal)
                )
            );
        await InspectionInput.ClickAsync(accessory);
        checks.Add(
            new(
                "Footer accessory remains reachable",
                string.Equals(sample.AccessoryResult, "Accessory invoked 附加动作已执行", StringComparison.Ordinal)
            )
        );
    }

    internal static async Task PageAsync(Window window, PageScaffoldSample sample, List<VerificationCheck> checks)
    {
        var page = InspectionInput.Named<PageScaffold>(window, "PagePreview");
        var before = page.Body?.Bounds.Position;
        sample.IsBusy = true;
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Busy indication keeps body position",
                page.Body?.Bounds.Position == before,
                before?.ToString(),
                page.Body?.Bounds.Position.ToString()
            )
        );
        sample.IsBusy = false;
        sample.IsEmpty = true;
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Empty state replaces body",
                page.EmptyContent?.IsEffectivelyVisible == true && page.Body?.IsEffectivelyVisible == false
            )
        );
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(window, "Show content 显示内容"));
        checks.Add(new("Empty-state action restores body", !sample.IsEmpty));
    }

    private static WindowSizeClass ExpectedClass(double width)
    {
        if (width < MediumWidth)
            return WindowSizeClass.Compact;
        if (width < ExpandedWidth)
            return WindowSizeClass.Medium;
        return width < LargeWidth ? WindowSizeClass.Expanded : WindowSizeClass.Large;
    }
}
