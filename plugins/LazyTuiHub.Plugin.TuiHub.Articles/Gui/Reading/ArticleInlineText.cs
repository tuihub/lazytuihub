using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "MA0182",
    Justification = "Instantiated from compiled Avalonia XAML."
)]
internal sealed class ArticleInlineText : SelectableTextBlock
{
    private const double LinkLineSpacing = 6;
    private readonly List<IDisposable> subscriptions = [];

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

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearSubscriptions();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RunsProperty || change.Property == OpenLinkCommandProperty)
            RebuildInlines();
    }

    private void ClearSubscriptions()
    {
        foreach (var subscription in subscriptions)
            subscription.Dispose();
        subscriptions.Clear();
    }

    private void RebuildInlines()
    {
        ClearSubscriptions();
        Inlines ??= new InlineCollection();
        Inlines.Clear();
        var runs = Runs ?? [];
        var hasLinks = false;
        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            if (run.Link is { } uri)
            {
                hasLinks = true;
                Inlines.Add(BuildLink(run, uri));
                if (
                    i + 1 < runs.Count
                    && !run.Text.EndsWith(' ')
                    && runs[i + 1].Text.Length > 0
                    && !char.IsWhiteSpace(runs[i + 1].Text[0])
                    && !char.IsPunctuation(runs[i + 1].Text[0])
                )
                    Inlines.Add(new Run(" "));
            }
            else
                Inlines.Add(BuildRun(run));
        }
        if (hasLinks)
        {
            LineHeight = double.NaN;
            LineSpacing = LinkLineSpacing;
        }
        else
        {
            ClearValue(LineHeightProperty);
            ClearValue(LineSpacingProperty);
        }
    }

    private static Inline BuildRun(ArticleRun run)
    {
        var leaf = new Run(run.Text);
        if (run.Code)
        {
            leaf.Bind(TextElement.FontFamilyProperty, new DynamicResourceExtension("UniversalMonoFont"));
            leaf.Bind(Span.BackgroundProperty, new DynamicResourceExtension("UniversalSurfaceBrush"));
        }
        Inline inline = leaf;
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
        return inline;
    }

    private InlineUIContainer BuildLink(ArticleRun run, Uri uri)
    {
        var label = new TextBlock
        {
            TextDecorations = Avalonia.Media.TextDecorations.Underline,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.Inlines ??= new InlineCollection();
        label.Inlines.Add(BuildRun(run));
        subscriptions.Add(label.Bind(FontSizeProperty, this.GetObservable(FontSizeProperty)));
        subscriptions.Add(label.Bind(FontFamilyProperty, this.GetObservable(FontFamilyProperty)));
        subscriptions.Add(label.Bind(FontWeightProperty, this.GetObservable(FontWeightProperty)));
        subscriptions.Add(label.Bind(FontStyleProperty, this.GetObservable(FontStyleProperty)));
        label.Bind(ForegroundProperty, new DynamicResourceExtension("UniversalAccentBrush"));
        var link = new HyperlinkButton
        {
            Content = label,
            Command = OpenLinkCommand,
            CommandParameter = uri,
            Padding = default,
            Margin = default,
            BorderThickness = default,
            MinWidth = 0,
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(link, uri.AbsoluteUri);
        AutomationProperties.SetName(link, run.Text);
        return new InlineUIContainer(link) { BaselineAlignment = BaselineAlignment.TextBottom };
    }
}
