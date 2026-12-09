using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using LazyTuiHub.Sdk;
using LazyTuiHub.UniversalUi;
using Xunit;

namespace LazyTuiHub.Tests.UniversalUi;

[Collection(AvaloniaUiCollection.Name)]
public sealed class UniversalImageLoaderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task WidthSpecificCachingHonorsHttpPolicyAndKeepsConsumerLeasesAlive(bool noStore) =>
        UniversalUiTest.RunAsync(async ui =>
        {
            using var handler = new ImageResponseHandler(CreatePng(), noStore);
            using var client = new HttpClient(handler);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
            using var loader = new UniversalImageLoader(client);
            using var first = await ui.CompleteAsync(loader.LoadAsync("https://images.example/cover.png", 20));
            using var repeated = await ui.CompleteAsync(loader.LoadAsync("https://images.example/cover.png", 20));
            using var smaller = await ui.CompleteAsync(loader.LoadAsync("https://images.example/cover.png", 10));
            Assert.Equal(new PixelSize(20, 30), Assert.IsType<Bitmap>(first.Image).PixelSize);
            Assert.Equal(new PixelSize(10, 15), Assert.IsType<Bitmap>(smaller.Image).PixelSize);
            if (noStore)
                Assert.NotSame(first.Image, repeated.Image);
            else
                Assert.Same(first.Image, repeated.Image);
            Assert.NotSame(first.Image, smaller.Image);
            Assert.Equal(noStore ? 3 : 2, handler.UserAgents.Count);
            Assert.All(handler.UserAgents, userAgent => Assert.Equal(PluginHttpIdentity.UserAgent, userAgent));
            loader.Dispose();
            using var encoded = new MemoryStream();
            Assert.IsType<Bitmap>(first.Image).Save(encoded, new PngBitmapEncoderOptions());
            Assert.True(encoded.Length > 0);
        });

    private static byte[] CreatePng()
    {
        using var image = new RenderTargetBitmap(new PixelSize(20, 30));
        using (var drawing = image.CreateDrawingContext())
            drawing.FillRectangle(Brushes.CornflowerBlue, new Rect(0, 0, 20, 30));
        using var stream = new MemoryStream();
        image.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }
}
