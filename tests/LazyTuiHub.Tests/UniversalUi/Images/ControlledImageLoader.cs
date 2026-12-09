using Avalonia;
using Avalonia.Media;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Tests.UniversalUi;

internal sealed class ControlledImageLoader : IUniversalImageLoader
{
    internal List<Request> Requests { get; } = [];

    public Task<UniversalImageLease> LoadAsync(
        string source,
        int decodeWidth,
        CancellationToken cancellationToken = default
    )
    {
        var request = new Request(source, decodeWidth, cancellationToken);
        Requests.Add(request);
        return request.Completion.Task;
    }

    internal sealed class Request(string source, int width, CancellationToken token)
    {
        internal TaskCompletionSource<UniversalImageLease> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal string Source { get; } = source;
        internal int Width { get; } = width;
        internal CancellationToken Token { get; } = token;
        internal int Released { get; private set; }

        internal void Complete()
        {
            var image = new DrawingImage
            {
                Drawing = new GeometryDrawing
                {
                    Brush = Brushes.CornflowerBlue,
                    Geometry = new RectangleGeometry(new Rect(0, 0, 20, 30)),
                },
            };
            Completion.SetResult(new UniversalImageLease(image, () => Released++));
        }
    }
}
