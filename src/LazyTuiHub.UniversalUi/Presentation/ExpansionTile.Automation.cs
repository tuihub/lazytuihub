using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace LazyTuiHub.UniversalUi;

public sealed partial class ExpansionTile
{
    private sealed class ExpansionTileAutomationPeer : ControlAutomationPeer, IExpandCollapseProvider
    {
        private readonly ExpansionTile tile;

        internal ExpansionTileAutomationPeer(ExpansionTile owner)
            : base(owner)
        {
            tile = owner;
            owner.PropertyChanged += OwnerPropertyChanged;
        }

        public ExpandCollapseState ExpandCollapseState => State(tile.IsExpanded);
        public bool ShowsMenu => false;

        public void Expand() => tile.SetCurrentValue(IsExpandedProperty, true);

        public void Collapse() => tile.SetCurrentValue(IsExpandedProperty, false);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Expander;

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        protected override string? GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrEmpty(name) && tile.header is { } header
                ? CreatePeerForElement(header).GetName()
                : name;
        }

        private void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == IsExpandedProperty)
                RaisePropertyChangedEvent(
                    ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                    State(change.GetOldValue<bool>()),
                    State(change.GetNewValue<bool>())
                );
        }

        private static ExpandCollapseState State(bool expanded) =>
            expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;
    }
}
