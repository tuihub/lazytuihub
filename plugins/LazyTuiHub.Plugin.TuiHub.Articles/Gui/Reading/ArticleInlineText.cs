using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "MA0182",
    Justification = "Instantiated from compiled Avalonia XAML."
)]
internal sealed class ArticleInlineText : SelectableTextBlock
{
    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);
    public static readonly StyledProperty<IReadOnlyList<ArticleRun>?> RunsProperty = AvaloniaProperty.Register<
        ArticleInlineText,
        IReadOnlyList<ArticleRun>?
    >(nameof(Runs));
    public static readonly StyledProperty<ICommand?> OpenLinkCommandProperty = AvaloniaProperty.Register<
        ArticleInlineText,
        ICommand?
    >(nameof(OpenLinkCommand));
    public IReadOnlyList<ArticleRun>? Runs
    {
        get => GetValue(RunsProperty);
        set => SetValue(RunsProperty, value);
    }
    public ICommand? OpenLinkCommand
    {
        get => GetValue(OpenLinkCommandProperty);
        set => SetValue(OpenLinkCommandProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RunsProperty || change.Property == OpenLinkCommandProperty)
            RebuildInlines();
    }

    private void RebuildInlines()
    {
        Inlines ??= new InlineCollection();
        Inlines.Clear();
        foreach (var run in Runs ?? [])
        {
            Inline inline = new Run(run.Text);
            if (run.Bold)
            {
                var bold = new Bold();
                bold.Inlines.Add(inline);
                inline = bold;
            }
            if (run.Italic)
            {
                var italic = new Italic();
                italic.Inlines.Add(inline);
                inline = italic;
            }
            if (run.Code)
            {
                var code = new SelectableTextBlock
                {
                    Text = run.Text,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    Classes = { "mono" },
                };
                code.Bind(BackgroundProperty, new DynamicResourceExtension("UniversalSurfaceBrush"));
                inline = new InlineUIContainer(code);
            }
            if (run.Link is { } uri)
            {
                var label = new TextBlock
                {
                    TextDecorations = Avalonia.Media.TextDecorations.Underline,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                };
                label.Inlines ??= new InlineCollection();
                label.Inlines.Add(inline);
                label.Bind(FontSizeProperty, this.GetObservable(FontSizeProperty));
                label.Bind(FontFamilyProperty, this.GetObservable(FontFamilyProperty));
                label.Bind(FontWeightProperty, this.GetObservable(FontWeightProperty));
                label.Bind(FontStyleProperty, this.GetObservable(FontStyleProperty));
                label.Bind(ForegroundProperty, new DynamicResourceExtension("UniversalAccentBrush"));
                var link = new HyperlinkButton
                {
                    Content = label,
                    Command = OpenLinkCommand,
                    CommandParameter = uri,
                    Padding = default,
                    MinHeight = 0,
                };
                ToolTip.SetTip(link, uri.AbsoluteUri);
                AutomationProperties.SetName(link, run.Text);
                inline = new InlineUIContainer(link);
            }
            Inlines.Add(inline);
        }
    }
}
