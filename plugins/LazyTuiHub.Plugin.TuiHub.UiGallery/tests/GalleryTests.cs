using System.Reflection;
using System.Text.Json.Serialization;
using LazyTuiHub.Plugin.TuiHub.UiGallery;
using LazyTuiHub.Sdk.Ui;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class GalleryTests
{
    [Fact]
    public async Task IndexReachesCompiledExamplesForEveryComponent()
    {
        var token = TestContext.Current.CancellationToken;
        var gallery = new GalleryPage();
        var index = (await gallery.LoadAsync(new(new Dictionary<string, string>(), ""), token)).Document!;
        var links = index.Sections.SelectMany(s => s.Links ?? []).ToArray();
        var sidebar = gallery.Navigation.Single().Choices.Where(c => c.Id != "overview").ToArray();
        Assert.Equal(sidebar.Select(c => c.Id), links.Select(l => l.Filters["entry"]));
        Assert.Equal(links.Length, sidebar.DistinctBy(c => c.Id).Count());
        var inspected = new HashSet<Type>();
        var windows = new HashSet<(string Key, string? InitialAction)>();
        foreach (var link in links)
        {
            var document = (await gallery.LoadAsync(new(link.Filters, ""), token)).Document!;
            Assert.Equal(link.Title, document.Breadcrumbs!.Current);
            Assert.False(string.IsNullOrWhiteSpace(document.Contract));
            foreach (var section in document.Sections)
            {
                Assert.False(string.IsNullOrWhiteSpace(section.Usage?.Source));
                var components = section
                    .Content.Concat(section.Controls ?? [])
                    .SelectMany(c => c.DescendantsAndSelf())
                    .ToArray();
                inspected.UnionWith(components.Select(c => c.GetType()));
                windows.UnionWith(
                    components
                        .OfType<UiWindowLink>()
                        .Select(w => (w.Key, w.InitialAction))
                        .Concat(components.OfType<UiWorkspacePane>().Select(p => (p.Key, InitialAction: (string?)null)))
                );
            }
        }
        foreach (var target in windows)
        {
            var child = gallery.OpenWindow(target.Key);
            var scene = await child.LoadAsync(new(new Dictionary<string, string>(), ""), token);
            Assert.True(scene.Items.Count > 0 || scene.Document != null || scene.Sections?.Count > 0);
            if (target.InitialAction is { } action)
                Assert.Contains(scene.Actions!, candidate => candidate.Id == action);
        }
        var contracts = typeof(UiComponent).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(a => a.DerivedType);
        Assert.Empty(contracts.Except(inspected));
    }

    [Fact]
    public async Task SearchFindsDisclosureByItsCommonName()
    {
        var gallery = new GalleryPage();
        var matches = await gallery.LoadAsync(
            new(new Dictionary<string, string>(), "", "accordion"),
            TestContext.Current.CancellationToken
        );
        Assert.Contains(matches.Document!.Sections.SelectMany(s => s.Links ?? []), link =>
            link.Filters["entry"] == "disclosure"
        );
    }
}
