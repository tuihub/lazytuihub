using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Inputs;

namespace LazyTuiHub.UniversalUi.Gallery.Verification;

internal static class InputInteractions
{
    internal static async Task SearchAsync(Window window, SearchFieldSample sample, List<VerificationCheck> checks)
    {
        var editor = InspectionInput.Named<SearchField>(window, "SearchEditor");
        await InspectionInput.TypeAsync(window, editor, "PRD 搜索");
        checks.Add(
            new(
                "Search updates the single bound property",
                string.Equals(sample.Query, "PRD 搜索", StringComparison.Ordinal),
                "PRD 搜索",
                sample.Query
            )
        );
        await InspectionInput.ClickAsync(InspectionInput.Accessible<Button>(editor, sample.ClearLabel));
        checks.Add(
            new(
                "Clear keeps editor focus and binding",
                string.IsNullOrEmpty(sample.Query) && ReferenceEquals(window.FocusManager?.GetFocusedElement(), editor),
                "Empty value; same focused editor",
                sample.Query
            )
        );
        window.KeyTextInput("After clear 清空后");
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Typing after clear still updates binding",
                string.Equals(sample.Query, "After clear 清空后", StringComparison.Ordinal),
                "After clear 清空后",
                sample.Query
            )
        );
    }

    internal static async Task TokensAsync(Window window, TokenFieldSample sample, List<VerificationCheck> checks)
    {
        const string value = "Matrix 验收";
        var field = InspectionInput.Named<TokenField>(window, "TokenEditor");
        var editor = field.GetVisualDescendants().OfType<TextBox>().Single();
        await InspectionInput.TypeAsync(window, editor, value);
        InspectionInput.Press(window, Key.Enter);
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Enter adds a token to the supplied list",
                sample.Tokens.Contains(value),
                value,
                sample.Tokens.ToArray()
            )
        );
        checks.Add(
            new(
                "Token insertion preserves the native editor",
                ReferenceEquals(editor, field.GetVisualDescendants().OfType<TextBox>().Single())
                    && ReferenceEquals(window.FocusManager?.GetFocusedElement(), editor)
            )
        );
        await InspectionInput.ClickAsync(
            InspectionInput.Accessible<Button>(field, field.RemoveButtonText + " " + value)
        );
        checks.Add(new("Token removal updates the supplied list", !sample.Tokens.Contains(value)));
        checks.Add(
            new(
                "Token removal preserves the editor instance",
                ReferenceEquals(editor, field.GetVisualDescendants().OfType<TextBox>().Single())
            )
        );
        const string commaValue = "Comma 逗号";
        await InspectionInput.TypeAsync(window, editor, commaValue);
        window.KeyTextInput(",");
        await InspectionInput.RenderAsync();
        checks.Add(
            new(
                "Comma adds the supplied token and clears draft",
                sample.Tokens.Contains(commaValue) && string.IsNullOrEmpty(sample.Draft),
                commaValue,
                sample.Tokens.ToArray()
            )
        );
        InspectionInput.Press(window, Key.Back);
        await InspectionInput.RenderAsync();
        checks.Add(new("Empty-draft Backspace removes the last token", !sample.Tokens.Contains(commaValue)));
        checks.Add(
            new(
                "Comma and Backspace preserve the actual editor",
                ReferenceEquals(editor, field.GetVisualDescendants().OfType<TextBox>().Single())
                    && ReferenceEquals(window.FocusManager?.GetFocusedElement(), editor)
            )
        );
    }
}
