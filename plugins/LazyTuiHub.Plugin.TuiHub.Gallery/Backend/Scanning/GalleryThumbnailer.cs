using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using SkiaSharp;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed class GalleryThumbnailer(string pluginDataDirectory) : IGalleryImageInspector
{
    private const int MaxThumbnailEdge = 560;
    private const int JpegQuality = 84;
    private const int RgbaStride = 4;
    private const int RedChannel = 0;
    private const int GreenChannel = 1;
    private const int BlueChannel = 2;
    private const int AlphaChannel = 3;
    private const int MinimumAlpha = 32;
    private const int HashBufferSize = 81920;
    private const byte BackdropTone = 0x20;
    private const byte OpaqueAlpha = 0xFF;
    private const double UltrawideRatio = 2.0;
    private const double LandscapeRatio = 1.15;
    private const double PortraitRatio = 0.85;
    private const string DefaultColor = "#2E3440";
    private const string ThumbnailsFolder = "thumbnails";
    private const string JpegExtension = ".jpg";

    private static readonly SKColor ThumbnailBackdrop = new(BackdropTone, BackdropTone, BackdropTone, OpaqueAlpha);
    private static readonly SKSamplingOptions LinearSampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    private readonly string thumbnailDirectory = Path.Combine(pluginDataDirectory, ThumbnailsFolder);

    public string ThumbnailPath(string sha256) => Path.Combine(thumbnailDirectory, sha256 + JpegExtension);

    public GalleryScannedImage InspectOrReuse(FileInfo file, IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (
            knownFiles is not null
            && knownFiles.TryGetValue(file.FullName, out var cached)
            && cached.FileSize == file.Length
            && cached.MtimeUnix == new DateTimeOffset(file.LastWriteTimeUtc).ToUnixTimeSeconds()
            && !string.IsNullOrEmpty(cached.Image.Md5)
            && cached.Image.SpatialPalette is { Length: SpatialColorPalette.BlobLength }
            && File.Exists(ThumbnailPath(cached.Image.Sha256))
        )
            return cached.Image;

        return InspectAndCache(file);
    }

    public GalleryScannedImage InspectAndCache(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var (sha256, md5) = ComputeDigests(file.FullName);
        var format = NormalizeFormat(file.Extension.TrimStart('.').ToLowerInvariant());
        var thumbPath = ThumbnailPath(sha256);

        using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var codec = SKCodec.Create(stream, out var createResult);
        if (
            createResult is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)
            || codec.Info.Width <= 0
            || codec.Info.Height <= 0
        )
            throw new InvalidDataException($"Unable to decode image '{file.Name}' ({createResult}).");

        var width = codec.Info.Width;
        var height = codec.Info.Height;
        var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var decoded = new SKBitmap(decodeInfo);
        var codecResult = codec.GetPixels(decodeInfo, decoded.GetPixels());
        if (codecResult is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            throw new InvalidDataException($"Failed to read pixel data for image '{file.Name}' ({codecResult}).");

        var sampleInfo = new SKImageInfo(
            SpatialColorPalette.SampleEdge,
            SpatialColorPalette.SampleEdge,
            SKColorType.Rgba8888,
            SKAlphaType.Unpremul
        );
        using var sample100 = decoded.Resize(sampleInfo, LinearSampling);
        if (sample100 is null)
            throw new InvalidDataException($"Unable to scale image '{file.Name}' for color indexing.");

        var sampleSpan = sample100.GetPixelSpan();
        var spatialPalette = SpatialColorPalette.Extract(sampleSpan);
        var dominant = ComputeDominantColor(sampleSpan);

        if (!File.Exists(thumbPath))
            SaveThumbnail(decoded, thumbPath);

        return new(
            sha256,
            md5,
            width,
            height,
            ClassifyAspect(width, height),
            format,
            file.Length,
            dominant,
            spatialPalette
        );
    }

    public static string ClassifyAspect(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return "square";
        var ratio = (double)width / height;
        if (ratio >= UltrawideRatio)
            return "ultrawide";
        if (ratio >= LandscapeRatio)
            return "landscape";
        if (ratio <= PortraitRatio)
            return "portrait";
        return "square";
    }

    private void SaveThumbnail(SKBitmap decoded, string thumbPath)
    {
        Directory.CreateDirectory(thumbnailDirectory);
        var (dstW, dstH) = TargetDimensions(decoded.Width, decoded.Height);

        using var surfaceBitmap = new SKBitmap(new SKImageInfo(dstW, dstH, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(surfaceBitmap))
        {
            canvas.Clear(ThumbnailBackdrop);
            using var sourceImage = SKImage.FromBitmap(decoded);
            canvas.DrawImage(sourceImage, new SKRect(0, 0, dstW, dstH), LinearSampling);
        }

        using var finalImage = SKImage.FromBitmap(surfaceBitmap);
        using var encoded = finalImage.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        if (encoded is null)
            return;

        var tempPath = $"{thumbPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                encoded.SaveTo(output);
            File.Move(tempPath, thumbPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    private static (int Width, int Height) TargetDimensions(int srcW, int srcH)
    {
        if (srcW <= MaxThumbnailEdge && srcH <= MaxThumbnailEdge)
            return (srcW, srcH);
        var scale = Math.Min((double)MaxThumbnailEdge / srcW, (double)MaxThumbnailEdge / srcH);
        return (Math.Max(1, (int)Math.Round(srcW * scale)), Math.Max(1, (int)Math.Round(srcH * scale)));
    }

    private static string ComputeDominantColor(ReadOnlySpan<byte> sampleRgba)
    {
        long sumR = 0;
        long sumG = 0;
        long sumB = 0;
        long count = 0;

        for (var idx = 0; idx + RgbaStride <= sampleRgba.Length; idx += RgbaStride)
        {
            if (sampleRgba[idx + AlphaChannel] < MinimumAlpha)
                continue;
            sumR += sampleRgba[idx + RedChannel];
            sumG += sampleRgba[idx + GreenChannel];
            sumB += sampleRgba[idx + BlueChannel];
            count++;
        }

        if (count == 0)
            return DefaultColor;

        var r = (int)(sumR / count);
        var g = (int)(sumG / count);
        var b = (int)(sumB / count);
        return string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");
    }

    [SuppressMessage(
        "Security",
        "CA5351:Do Not Use Broken Cryptographic Algorithms",
        Justification = "MD5 is computed strictly as a non-cryptographic content fingerprint for matching artwork records against external image catalogs such as Danbooru."
    )]
    private static (string Sha256, string Md5) ComputeDigests(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        var buffer = new byte[HashBufferSize];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            sha.AppendData(buffer, 0, read);
            md5.AppendData(buffer, 0, read);
        }
        return (Convert.ToHexStringLower(sha.GetHashAndReset()), Convert.ToHexStringLower(md5.GetHashAndReset()));
    }

    private static string NormalizeFormat(string ext) =>
        string.Equals(ext, "jpg", StringComparison.Ordinal) ? "jpeg" : ext;
}
