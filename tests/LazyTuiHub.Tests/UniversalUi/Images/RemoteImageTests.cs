using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class RemoteImageTests
{
    [Fact]
    public Task ScrollingOutOfTheViewportCancelsAndReturningRestartsThePendingSource() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var loader = new ControlledImageLoader();
            var image = new RemoteImage
            {
                Source = "visible",
                Loader = loader,
                Width = 100,
                Height = 80,
            };
            var scroller = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        image,
                        new Border { Height = 700 },
                    },
                },
            };
            await ui.ShowAsync(scroller);
            var first = Assert.Single(loader.Requests);
            scroller.Offset = new Avalonia.Vector(0, 400);
            await ui.Driver.UntilAsync(
                () => first.Token.IsCancellationRequested,
                "A clipped but still attached image cancels its request."
            );
            Assert.False(image.IsLoading);
            scroller.Offset = default;
            await ui.Driver.UntilAsync(
                () => loader.Requests.Count == 2,
                "Returning into the viewport starts the source again."
            );
            first.Complete();
            loader.Requests[1].Complete();
            await ui.Driver.UntilAsync(
                () => image.HasImage && first.Released == 1,
                "The visible image accepts only its current result."
            );
            Assert.Equal(ImageLoadState.Loaded, image.LoadState);
        });

    [Fact]
    public Task ReplacementAndDetachCancelRequestsAndReleaseLateImages() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var loader = new ControlledImageLoader();
            var image = new RemoteImage
            {
                Source = "first",
                Loader = loader,
                AlternativeText = "Artwork",
            };
            var parent = new StackPanel { Children = { image } };
            await ui.ShowAsync(parent);
            var first = Assert.Single(loader.Requests);
            Assert.Equal("first", first.Source);
            Assert.Equal(360, first.Width);
            image.Source = "second";
            var second = loader.Requests[1];
            Assert.True(first.Token.IsCancellationRequested);
            first.Complete();
            await ui.Driver.UntilAsync(
                () => first.Released == 1,
                "A replaced image is released even when its loader completes late."
            );
            Assert.False(image.HasImage);
            Assert.True(image.IsLoading);
            second.Complete();
            await ui.Driver.UntilAsync(() => image.HasImage, "The current source replaces the placeholder.");
            Assert.Equal(ImageLoadState.Loaded, image.LoadState);
            Assert.Equal("Artwork", ControlAutomationPeer.CreatePeerForElement(image).GetName());
            image.Source = "offscreen";
            var offscreen = loader.Requests[2];
            Assert.Equal(1, second.Released);
            parent.Children.Remove(image);
            Assert.True(offscreen.Token.IsCancellationRequested);
            Assert.Equal(ImageLoadState.Empty, image.LoadState);
            offscreen.Complete();
            await ui.Driver.UntilAsync(
                () => offscreen.Released == 1,
                "An image detached from the window releases a late result."
            );
            Assert.False(image.HasImage);
            Assert.Null(image.Error);
        });

    [Fact]
    public Task FailureKeepsTheAlternativeTextAndAStretchableConsumerPlaceholder() =>
        UniversalUiTest.RunAsync(async ui =>
        {
            var loader = new ControlledImageLoader();
            var image = new RemoteImage
            {
                Source = "missing",
                Loader = loader,
                AlternativeText = "An unavailable illustration",
            };
            await ui.ShowAsync(image);
            var failure = new HttpRequestException("The controlled source failed.");
            Assert.Single(loader.Requests).Completion.SetException(failure);
            await ui.Driver.UntilAsync(
                () => image.LoadState == ImageLoadState.Failed,
                "A failed request publishes its diagnostic and fallback."
            );
            Assert.Same(failure, image.Error);
            Assert.False(image.HasImage);
            Assert.False(image.IsLoading);
            var presenter = image
                .GetVisualDescendants()
                .OfType<ContentPresenter>()
                .Single(part => part.Name == "PART_Placeholder");
            Assert.Equal("An unavailable illustration", Assert.IsType<TextBlock>(presenter.Content).Text);
            var custom = new Grid();
            image.Placeholder = custom;
            await ui.Driver.SettleAsync();
            Assert.Same(custom, presenter.Content);
            Assert.Equal(Avalonia.Layout.HorizontalAlignment.Stretch, presenter.HorizontalContentAlignment);
            Assert.Equal(Avalonia.Layout.VerticalAlignment.Stretch, presenter.VerticalContentAlignment);
        });
}
