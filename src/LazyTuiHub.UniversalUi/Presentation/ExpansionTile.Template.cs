using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

public sealed partial class ExpansionTile
{
    private static Control BuildTemplate(ExpansionTile owner, INameScope _)
    {
        var rowHeader = new ListTile { Classes = { "universal-expansion-header" } };
        rowHeader.Bind(ListTile.LeadingProperty, owner.GetObservable(LeadingProperty));
        rowHeader.Bind(ListTile.TitleProperty, owner.GetObservable(TitleProperty));
        rowHeader.Bind(ListTile.DescriptionProperty, owner.GetObservable(DescriptionProperty));
        rowHeader.Bind(ListTile.TrailingProperty, owner.GetObservable(TrailingProperty));
        owner.header = rowHeader;
        var content = new ContentPresenter { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        content.Bind(ContentPresenter.ContentProperty, owner.GetObservable(ContentProperty));
        content.Bind(ContentPresenter.ContentTemplateProperty, owner.GetObservable(ContentTemplateProperty));
        if (UniversalStyles.GetDesign(owner) == UniversalDesign.Fluent)
        {
            var settings = new FASettingsExpander
            {
                Header = rowHeader,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            settings.Items.Add(
                new FASettingsExpanderItem
                {
                    Content = content,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                }
            );
            settings.Bind(
                FASettingsExpander.IsExpandedProperty,
                new Binding(nameof(IsExpanded)) { Source = owner, Mode = BindingMode.TwoWay }
            );
            settings.TemplateApplied += (_, _) =>
            {
                if (settings.GetVisualDescendants().OfType<Expander>().FirstOrDefault() is { } native)
                {
                    AutomationProperties.SetAccessibilityView(native, AccessibilityView.Raw);
                    owner.SetNativeExpander(native);
                }
            };
            AutomationProperties.SetAccessibilityView(settings, AccessibilityView.Raw);
            return settings;
        }
        var expander = new Expander
        {
            Header = rowHeader,
            Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        expander.Bind(
            Expander.IsExpandedProperty,
            new Binding(nameof(IsExpanded)) { Source = owner, Mode = BindingMode.TwoWay }
        );
        AutomationProperties.SetAccessibilityView(expander, AccessibilityView.Raw);
        owner.SetNativeExpander(expander);
        return expander;
    }
}
