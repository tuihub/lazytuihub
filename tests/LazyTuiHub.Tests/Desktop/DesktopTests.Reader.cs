using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.Tests.UniversalUi;
using LazyTuiHub.UniversalUi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed partial class DesktopTests
{
    [Fact]
    public async Task ReaderSubscribesSearchesAndSafelyReadsWithoutDiscardingItsSelection()
    {
        using var workspace = new PluginWorkspace();
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var feed = builder.Build();
        feed.MapGet("/feed", (HttpRequest request) =>
            Results.Text(
                ReaderFeed.Replace("ARTICLE_ORIGIN", request.Scheme + "://" + request.Host, StringComparison.Ordinal),
                "application/rss+xml"
            )
        );
        await feed.StartAsync(token);
        try
        {
            await UniversalUiTest.RunAsync(async ui =>
            {
                var platform = new DesktopTestPlatform();
                using (var host = CreateUiHost(workspace, platform, ui.Window))
                {
                    await host.StartAsync(token);
                    var reader = host
                        .Services.GetServices<DesktopModuleDescriptor>()
                        .Single(module => module.Id == "reader")
                        .Create(host.Services);
                    await Assert.IsAssignableFrom<IWorkspaceViewModel>(reader.DataContext).InitializeAsync();
                    await ui.Driver.ResizeAsync(1280, 800);
                    await ui.ShowAsync(reader);
                    var empty = reader
                        .GetVisualDescendants()
                        .OfType<EmptyState>()
                        .Single(state => state.Title == "No subscriptions yet");
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(empty, "Add subscription"));
                    await ui.Driver.TypeAsync(
                        DesktopUiDriver.Named<TextBox>(reader, "Feed URL"),
                        feed.Urls.Single() + "/feed"
                    );
                    await ui.Driver.TypeAsync(
                        DesktopUiDriver.Named<TextBox>(reader, "Display name (optional)"),
                        "Field notes"
                    );
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(reader, "Subscribe"));
                    var layout = Assert.Single(reader.GetVisualDescendants().OfType<WorkspaceScaffold>());
                    await ui.Driver.UntilAsync(
                        () => !layout.IsDrawerOpen,
                        "The successful subscription closes its drawer."
                    );
                    await ui.Driver.UntilAsync(
                        () =>
                            reader
                                .GetVisualDescendants()
                                .OfType<ListBox>()
                                .Any(list =>
                                    list.IsEffectivelyVisible
                                    && Avalonia.Automation.AutomationProperties.GetName(list) == "Articles"
                                ),
                        "The first feed refresh displays the saved article list."
                    );
                    var articles = DesktopUiDriver.Named<ListBox>(reader, "Articles");
                    await ui.Driver.UntilAsync(
                        () => articles.ItemCount == 2,
                        "A new subscription performs its first fetch."
                    );
                    var operations = host.Services.GetRequiredService<ArticleOperations>();
                    Assert.Equal(2, (await operations.Summary(token)).SourceCounts.Sum(source => source.UnreadCount));
                    var smartViews = DesktopUiDriver.Named<ListBox>(reader, "Reader smart views");
                    await ui.Driver.ClickAsync(smartViews.ContainerFromIndex(0)!);
                    var search = DesktopUiDriver.Named<SearchField>(reader, "Search articles");
                    await ui.Driver.TypeAsync(search, "quasarneedle");
                    await ui.Driver.UntilAsync(
                        () => articles.ItemCount == 1,
                        "Full text search finds a term present only in the body."
                    );
                    await ui.Driver.ClickAsync(articles.ContainerFromIndex(0)!);
                    Assert.True(layout.IsInspectorOpen);
                    var text = ReadingText(reader);
                    Assert.Contains("Tom & Jerry", text);
                    Assert.Contains("print('safe native code')", text);
                    Assert.DoesNotContain("script secret", text);
                    Assert.DoesNotContain("iframe secret", text);
                    Assert.Contains(reader.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "•");
                    var link = Assert.Single(reader.GetVisualDescendants().OfType<HyperlinkButton>());
                    Assert.Equal(new Uri(feed.Urls.Single() + "/more"), link.CommandParameter);
                    await ui.Driver.ClickAsync(link);
                    Assert.Equal(new Uri(feed.Urls.Single() + "/more"), Assert.Single(platform.OpenedUris));
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(reader, "Mark read"));
                    await ui.Driver.UntilAsync(
                        () =>
                            reader
                                .GetVisualDescendants()
                                .OfType<Button>()
                                .Any(button =>
                                    button.IsEffectivelyVisible
                                    && Avalonia
                                        .Automation.Peers.ControlAutomationPeer.CreatePeerForElement(button)
                                        .GetName() == "Mark unread"
                                ),
                        "The selected article's read state updates in place."
                    );
                    Assert.Equal(1, (await operations.Summary(token)).SourceCounts.Sum(source => source.UnreadCount));
                    Assert.True(layout.IsInspectorOpen);
                    Assert.Contains("Tom & Jerry", ReadingText(reader));
                    await ui.Driver.CaptureAsync("reader-wide-article");
                    await ui.Driver.ResizeAsync(390, 800);
                    await ui.Driver.KeyAsync(ui.Window, Key.Escape);
                    Assert.False(layout.IsInspectorOpen);
                    Assert.True(articles.ContainerFromIndex(articles.SelectedIndex)!.IsFocused);
                    await ui.Driver.KeyAsync(ui.Window, Key.Enter);
                    Assert.True(layout.IsInspectorOpen);
                    await ui.Driver.CaptureAsync("reader-narrow-native-document");
                    await ui.Driver.ResizeAsync(1280, 800);
                    var subscriptions = DesktopUiDriver.Named<ListBox>(reader, "Subscriptions");
                    var more = DesktopUiDriver.Named<Button>(
                        subscriptions.ContainerFromIndex(0)!,
                        "Subscription actions"
                    );
                    await ui.Driver.ClickAsync(more);
                    var menu = Assert.IsType<MenuFlyout>(more.Flyout);
                    await ui.Driver.ClickAsync(
                        menu.Items.OfType<MenuItem>().Single(item => item.Header as string == "Rename…")
                    );
                    var rename = OpenDrawer(reader, "Rename subscription");
                    Assert.True(DesktopUiDriver.Named<TextBox>(rename, "Feed URL").IsReadOnly);
                    await ui.Driver.TypeAsync(
                        DesktopUiDriver.Named<TextBox>(rename, "Display name (optional)"),
                        "Renamed feed"
                    );
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(rename, "Save"));
                    await ui.Driver.UntilAsync(
                        () =>
                            !layout.IsDrawerOpen
                            && subscriptions
                                .GetVisualDescendants()
                                .OfType<TextBlock>()
                                .Any(text => text.Text == "Renamed feed"),
                        "Renaming a subscription refreshes its sidebar label."
                    );
                    more = DesktopUiDriver.Named<Button>(subscriptions.ContainerFromIndex(0)!, "Subscription actions");
                    await ui.Driver.ClickAsync(more);
                    menu = Assert.IsType<MenuFlyout>(more.Flyout);
                    await ui.Driver.ClickAsync(
                        menu.Items.OfType<MenuItem>().Single(item => item.Header as string == "Unsubscribe…")
                    );
                    await ui.Driver.ClickAsync(DesktopUiDriver.Named<Button>(ui.Window, "Unsubscribe"));
                    await ui.Driver.UntilAsync(
                        () => subscriptions.ItemCount == 0,
                        "Confirmed unsubscribe removes the subscription from navigation."
                    );
                    Assert.Equal(2, (await operations.Summary(token)).SourceCounts.Sum(source => source.ArticleCount));
                    var all = smartViews.ContainerFromIndex(smartViews.SelectedIndex)!;
                    Assert.Equal(
                        "All articles",
                        Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(all).GetName()
                    );
                    host.Services.GetRequiredService<PluginRuntime>().SetEnabled("lazytuihub.plugin.tuihub.rss", false);
                }
                using var withoutRss = CreateUiHost(workspace, platform, ui.Window);
                var saved = withoutRss
                    .Services.GetServices<DesktopModuleDescriptor>()
                    .Single(module => module.Id == "reader")
                    .Create(withoutRss.Services);
                await Assert.IsAssignableFrom<IWorkspaceViewModel>(saved.DataContext).InitializeAsync();
                await ui.Driver.ResizeAsync(1280, 800);
                await ui.ShowAsync(saved);
                Assert.DoesNotContain(saved.GetVisualDescendants().OfType<Button>(), button =>
                    button.IsEffectivelyVisible
                    && Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(button).GetName()
                        == "Add subscription"
                );
                Assert.NotEmpty(DesktopUiDriver.Named<ListBox>(saved, "Articles").Items);
            });
        }
        finally
        {
            await feed.StopAsync(CancellationToken.None);
        }
    }

    private static string ReadingText(Control root) =>
        string.Join(
            ' ',
            root.GetVisualDescendants()
                .OfType<TextBlock>()
                .SelectMany(text =>
                    new[] { text.Text }.Concat(text.Inlines?.OfType<Run>().Select(run => run.Text) ?? [])
                )
        );

    private const string ReaderFeed = """
        <rss version="2.0"><channel><title>Field notes</title><link>ARTICLE_ORIGIN</link><description>Local reading fixture</description>
        <item><guid>first</guid><title>Native reading</title><link>ARTICLE_ORIGIN/articles/first</link><pubDate>Wed, 09 Dec 2026 10:00:00 GMT</pubDate>
        <description><![CDATA[<h2>A safe heading</h2><p>quasarneedle Tom &amp; Jerry <strong>read together</strong>. <a href="../more">Learn more</a><a href="javascript:alert(1)">Plain unsafe link</a></p><pre><code>print('safe native code')</code></pre><ul><li>First point</li><li>Second point</li></ul><script>script secret</script><iframe>iframe secret</iframe>]]></description></item>
        <item><guid>second</guid><title>Another saved article</title><link>ARTICLE_ORIGIN/articles/second</link><pubDate>Tue, 08 Dec 2026 10:00:00 GMT</pubDate><description>A different article without the search term.</description></item>
        </channel></rss>
        """;
}
