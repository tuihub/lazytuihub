using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

public sealed partial class AppShellScaffold
{
    private sealed class FluentDestination : FANavigationViewItem
    {
        protected override Type StyleKeyOverride => typeof(FANavigationViewItem);
        private static readonly StyledProperty<object?> SymbolProperty = AvaloniaProperty.Register<
            FluentDestination,
            object?
        >("Symbol");
        private static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<
            FluentDestination,
            string?
        >("Label");
        private readonly AppShellScaffold owner;
        private readonly ContentControl label;

        internal FluentDestination(AppShellScaffold owner, object? destination)
        {
            this.owner = owner;
            DataContext = destination;
            label = new ContentControl
            {
                Content = destination,
                ContentTemplate = owner.DestinationTemplate,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            Content = label;
            SetValue(LabelProperty, destination?.ToString());
            if (owner.DestinationLabelBinding is { } labelBinding)
                Bind(LabelProperty, labelBinding);
            if (owner.DestinationIconBinding is { } iconBinding)
                Bind(SymbolProperty, iconBinding);
            UpdateDestination();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (label is not null && (change.Property == SymbolProperty || change.Property == LabelProperty))
                UpdateDestination();
        }

        private void UpdateDestination()
        {
            var title = GetValue(LabelProperty) ?? "";
            AutomationProperties.SetName(this, title);
            ToolTip.SetTip(this, title);
            if (owner.DestinationTemplate is null)
                label.Content = title;
            var symbol = GetValue(SymbolProperty);
            IconSource =
                symbol is not null
                && owner.TryFindResource($"UniversalIcon.{symbol}", out var resource)
                && resource is Geometry geometry
                    ? new FAPathIconSource { Data = geometry }
                    : null;
        }
    }

    private sealed class DestinationContent : Grid
    {
        protected override Type StyleKeyOverride => typeof(Grid);

        internal DestinationContent(AppShellScaffold owner, object? destination, bool compact)
        {
            DataContext = destination;
            Classes.Add("universal-shell-destination");
            var icon = new SymbolIcon
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsVisible = owner.DestinationIconBinding is not null,
            };
            var label = new ContentPresenter
            {
                Content = destination,
                ContentTemplate = compact
                    ? owner.CompactDestinationTemplate ?? owner.DestinationTemplate
                    : owner.DestinationTemplate,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            if (label.ContentTemplate is null && owner.DestinationLabelBinding is { } labelBinding)
                label.Bind(ContentPresenter.ContentProperty, labelBinding);
            if (compact)
            {
                RowDefinitions = new RowDefinitions("Auto,Auto");
                label.HorizontalAlignment = HorizontalAlignment.Center;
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
}
