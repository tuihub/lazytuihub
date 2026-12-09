using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace LazyTuiHub.UniversalUi;

public sealed partial class ListTile
{
    private sealed class ListTileAutomationPeer(ListTile owner) : ControlAutomationPeer(owner)
    {
        protected override string? GetNameCore()
        {
            var declared = base.GetNameCore();
            return string.IsNullOrWhiteSpace(declared) ? SlotName(owner.Title, owner.titlePresenter?.Child) : declared;
        }

        protected override string? GetHelpTextCore() =>
            base.GetHelpTextCore() ?? SlotName(owner.Description, owner.descriptionPresenter?.Child);

        protected override bool IsContentElementCore() => false;

        protected override bool IsControlElementCore() => false;

        private static string? SlotName(object? content, Control? rendered) =>
            content switch
            {
                string text => text,
                Control control => CreatePeerForElement(control).GetName(),
                _ => rendered is null ? null : CreatePeerForElement(rendered).GetName(),
            };
    }
}
