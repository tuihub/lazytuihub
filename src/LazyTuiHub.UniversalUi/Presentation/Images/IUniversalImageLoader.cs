namespace LazyTuiHub.UniversalUi;

/// <summary>Loads one consumer-owned image lease at the requested decoded pixel width.</summary>
public interface IUniversalImageLoader
{
    Task<UniversalImageLease> LoadAsync(string source, int decodeWidth, CancellationToken cancellationToken = default);
}
