using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

public sealed partial class AppShellScaffold
{
    private sealed class MergedDestinationEntry : StackPanel
    {
        private const int LabelColumn = 2;
        private const int ChevronColumn = 3;

        protected override Type StyleKeyOverride => typeof(StackPanel);

        private readonly Button headerButton;
        private readonly Border accentIndicator;
        private readonly Control label;
        private readonly SymbolIcon chevron;
        private readonly Border subNavigationHost;
        private Avalonia.Data.BindingExpressionBase? subNavigationContextBinding;
        private bool isExpanded;

        internal object Destination { get; }

        internal MergedDestinationEntry(AppShellScaffold owner, object destination, bool fluent)
        {
            Destination = destination;
            Classes.Add("universal-shell-group");
            accentIndicator = new Border { Classes = { "universal-shell-fluent-indicator" }, IsVisible = false };
            var icon = new SymbolIcon
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsVisible = owner.DestinationIconBinding is not null,
            };
            if (owner.DestinationIconBinding is { } iconBinding)
                icon.Bind(SymbolIcon.SymbolProperty, iconBinding);
            label = CreateLabel(owner, destination, compact: false);
            label.Classes.Add("universal-shell-group-label");
            chevron = new SymbolIcon
            {
                Symbol = UniversalSymbol.ChevronRight,
                Size = SymbolIconSize.Inline,
                VerticalAlignment = VerticalAlignment.Center,
                Classes = { "universal-shell-group-chevron" },
                IsVisible = false,
            };
            Grid.SetColumn(icon, 1);
            Grid.SetColumn(label, LabelColumn);
            Grid.SetColumn(chevron, ChevronColumn);
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"),
                Classes = { "universal-shell-destination" },
                Children = { accentIndicator, icon, label, chevron },
            };
            headerButton = new Button
            {
                DataContext = destination,
                Classes = { "universal-shell-group-header" },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = row,
            };
            if (fluent)
                headerButton.Classes.Add("fluent");
            if (owner.DestinationLabelBinding is { } labelBinding)
            {
                headerButton.Bind(AutomationProperties.NameProperty, labelBinding);
                headerButton.Bind(ToolTip.TipProperty, labelBinding);
            }
            else
            {
                var fallback = destination.ToString() ?? string.Empty;
                AutomationProperties.SetName(headerButton, fallback);
                ToolTip.SetTip(headerButton, fallback);
            }
            headerButton.Click += (_, _) => owner.ActivateMergedDestination(Destination);
            subNavigationHost = new Border
            {
                Classes = { "universal-shell-subnav-host" },
                ClipToBounds = true,
                IsVisible = false,
                Opacity = 0,
            };
            subNavigationHost.SetValue(ScaffoldParts.EmbeddedNavigationProperty, true);
            Children.Add(headerButton);
            Children.Add(subNavigationHost);
        }

        internal void UpdateState(
            bool selected,
            bool compactRail,
            bool expanded,
            WorkspaceScaffold? hostedOwner,
            Control? hostedSubNavigation,
            bool animate
        )
        {
            var hasSubNav = selected && hostedSubNavigation is not null;
            var showExpanded = hasSubNav && expanded && !compactRail;
            headerButton.Classes.Set("selected", selected && !showExpanded);
            headerButton.Classes.Set("active-parent", selected && showExpanded);
            headerButton.Classes.Set("rail", compactRail);
            accentIndicator.IsVisible = selected && !showExpanded && headerButton.Classes.Contains("fluent");
            label.IsVisible = !compactRail;
            chevron.IsVisible = !compactRail && hasSubNav;
            if (hasSubNav)
            {
                if (!ReferenceEquals(subNavigationHost.Child, hostedSubNavigation))
                {
                    subNavigationContextBinding?.Dispose();
                    subNavigationContextBinding = hostedOwner is not null
                        ? subNavigationHost.Bind(
                            DataContextProperty,
                            new Avalonia.Data.Binding(nameof(DataContext)) { Source = hostedOwner }
                        )
                        : null;
                    subNavigationHost.Child = hostedSubNavigation;
                }
            }
            else if (subNavigationHost.Child is not null)
            {
                ReleaseHostedSubNavigation();
            }
            if (isExpanded != showExpanded || !animate)
            {
                isExpanded = showExpanded;
                ScaffoldAnimator.AnimateDisclosure(subNavigationHost, chevron, showExpanded, animate);
            }
        }

        internal void ReleaseHostedSubNavigation()
        {
            subNavigationContextBinding?.Dispose();
            subNavigationContextBinding = null;
            if (subNavigationHost.Child is not null)
                subNavigationHost.Child = null;
            subNavigationHost.ClearValue(DataContextProperty);
        }
    }

    private sealed class DestinationContent : Grid
    {
        protected override Type StyleKeyOverride => typeof(Grid);

        internal DestinationContent(AppShellScaffold owner, object? destination, bool compact, bool fluent)
        {
            DataContext = destination;
            Classes.Add("universal-shell-destination");
            var icon = new SymbolIcon
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsVisible = owner.DestinationIconBinding is not null,
            };
            var label = CreateLabel(owner, destination, compact);
            if (compact)
            {
                const double compactRowSpacing = 2;
                RowDefinitions = new RowDefinitions("Auto,Auto");
                RowSpacing = compactRowSpacing;
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.IsVisible = !fluent;
                Grid.SetRow(label, 1);
                label.Classes.Add("caption");
                Children.Add(new Border { Child = icon, Classes = { "universal-shell-rail-indicator" } });
            }
            else
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*");
                Grid.SetColumn(label, 1);
                Children.Add(icon);
            }
            Children.Add(label);
            if (owner.DestinationIconBinding is { } iconBinding)
                icon.Bind(SymbolIcon.SymbolProperty, iconBinding);
        }
    }

    private static Control CreateLabel(AppShellScaffold owner, object? destination, bool compact)
    {
        var template = compact
            ? owner.CompactDestinationTemplate ?? owner.DestinationTemplate
            : owner.DestinationTemplate;
        if (template is not null)
        {
            return new ContentControl
            {
                Content = destination,
                ContentTemplate = template,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            };
        }
        var text = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            TextAlignment = compact ? TextAlignment.Center : TextAlignment.Left,
        };
        if (owner.DestinationLabelBinding is { } labelBinding)
            text.Bind(TextBlock.TextProperty, labelBinding);
        else
            text.Text = destination?.ToString() ?? string.Empty;
        return text;
    }
}
