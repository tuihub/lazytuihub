using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class GalleryLocalMetadataReader
{
    private const int PngSignatureLength = 8;
    private const int ChunkHeaderLength = 8;
    private const int ChunkCrcLength = 4;
    private const int MaxChunkTextBytes = 64 * 1024;
    private const long MaxSidecarBytes = 512 * 1024;
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static GalleryObservationHint? Read(FileInfo file)
    {
        var sidecar = ReadSidecarJson(file);
        var png = string.Equals(file.Extension, ".png", StringComparison.OrdinalIgnoreCase)
            ? ReadPngTextChunks(file)
            : null;
        if (sidecar is null)
            return png;
        if (png is null)
            return sidecar;

        return new GalleryObservationHint(
            Provider: sidecar.Provider ?? png.Provider,
            ExternalId: sidecar.ExternalId ?? png.ExternalId,
            Category: sidecar.Category ?? png.Category,
            Creator: sidecar.Creator ?? png.Creator,
            Tags: MergeTags(sidecar.Tags, png.Tags),
            SourceUri: sidecar.SourceUri ?? png.SourceUri,
            Caption: sidecar.Caption ?? png.Caption,
            CapturedAt: sidecar.CapturedAt ?? png.CapturedAt
        );
    }

    private static GalleryObservationHint? ReadSidecarJson(FileInfo file)
    {
        var dir = file.DirectoryName;
        if (string.IsNullOrEmpty(dir))
            return null;

        var directSidecar = file.FullName + ".json";
        var stemSidecar = Path.Combine(dir, Path.GetFileNameWithoutExtension(file.Name) + ".json");
        string? candidate = null;
        if (File.Exists(directSidecar))
            candidate = directSidecar;
        else if (File.Exists(stemSidecar))
            candidate = stemSidecar;
        if (candidate is null)
            return null;

        try
        {
            var info = new FileInfo(candidate);
            if (info.Length == 0 || info.Length > MaxSidecarBytes)
                return null;
            using var stream = info.OpenRead();
            using var doc = JsonDocument.Parse(stream);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            var root = doc.RootElement;
            var creator = FirstString(root, "creator", "artist", "author");
            var title = FirstString(root, "title", "caption");
            var category = FirstString(root, "category");
            var sourceUri = FirstString(root, "source_uri", "source", "url");
            var tags = ReadStringList(root, "tags");
            var captured = TryParseTimestamp(FirstString(root, "date", "created_at", "captured_at"));

            if (
                creator is null
                && title is null
                && category is null
                && sourceUri is null
                && tags.Count == 0
                && !captured.HasValue
            )
                return null;

            return new GalleryObservationHint(
                Category: category,
                Creator: creator,
                Tags: tags.Count > 0 ? tags : null,
                SourceUri: sourceUri,
                Caption: title,
                CapturedAt: captured
            );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private const int ItxtHeaderPrefixBytes = 3;

    private static GalleryObservationHint? ReadPngTextChunks(FileInfo file)
    {
        try
        {
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> sig = stackalloc byte[PngSignatureLength];
            if (stream.Read(sig) != PngSignatureLength || !sig.SequenceEqual(PngSignature))
                return null;

            var collector = new PngMetadataCollector();
            ScanPngChunks(stream, collector);
            return collector.ToHint();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void ScanPngChunks(FileStream stream, PngMetadataCollector collector)
    {
        Span<byte> header = stackalloc byte[ChunkHeaderLength];
        while (stream.Read(header) == ChunkHeaderLength)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(header[..4]);
            var type = Encoding.ASCII.GetString(header[4..8]);
            if (length < 0 || string.Equals(type, "IEND", StringComparison.Ordinal))
                break;

            if (!ConsumePngChunk(stream, type, length, collector))
                break;
            if (stream.CanSeek)
                stream.Seek(ChunkCrcLength, SeekOrigin.Current);
        }
    }

    private static bool ConsumePngChunk(FileStream stream, string type, int length, PngMetadataCollector collector)
    {
        if (length <= MaxChunkTextBytes && type is "tEXt" or "iTXt")
        {
            var data = new byte[length];
            if (stream.Read(data, 0, length) != length)
                return false;
            if (TryDecodePngText(type, data, out var key, out var value))
                collector.Apply(key, value);
            return true;
        }

        if (!stream.CanSeek)
            return false;
        stream.Seek(length, SeekOrigin.Current);
        return true;
    }

    private static bool TryDecodePngText(string chunkType, byte[] data, out string key, out string value)
    {
        key = string.Empty;
        value = string.Empty;
        var sep = Array.IndexOf(data, (byte)0);
        if (sep <= 0 || sep + 1 >= data.Length)
            return false;

        key = Encoding.Latin1.GetString(data, 0, sep).Trim();
        if (string.Equals(chunkType, "tEXt", StringComparison.Ordinal))
        {
            value = Encoding.Latin1.GetString(data, sep + 1, data.Length - sep - 1).Trim();
            return value.Length > 0;
        }

        // Uncompressed iTXt: key\0compressionFlag\0compressionMethod\0langTag\0translatedKey\0utf8Text
        if (sep + ItxtHeaderPrefixBytes >= data.Length || data[sep + 1] != 0)
            return false;
        var langEnd = Array.IndexOf(data, (byte)0, sep + ItxtHeaderPrefixBytes);
        if (langEnd < 0 || langEnd + 1 >= data.Length)
            return false;
        var transEnd = Array.IndexOf(data, (byte)0, langEnd + 1);
        if (transEnd < 0 || transEnd + 1 >= data.Length)
            return false;
        value = Encoding.UTF8.GetString(data, transEnd + 1, data.Length - transEnd - 1).Trim();
        return value.Length > 0;
    }

    private sealed class PngMetadataCollector
    {
        private string? creator;
        private string? title;
        private string? source;
        private DateTimeOffset? captured;

        public void Apply(string key, string value)
        {
            if (
                creator is null
                && (
                    key.Equals("Author", StringComparison.OrdinalIgnoreCase)
                    || key.Equals("Artist", StringComparison.OrdinalIgnoreCase)
                )
            )
                creator = value;
            else if (title is null && key.Equals("Title", StringComparison.OrdinalIgnoreCase))
                title = value;
            else if (
                source is null
                && key.Equals("Source", StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(value, UriKind.Absolute, out _)
            )
                source = value;
            else if (!captured.HasValue && key.Equals("Creation Time", StringComparison.OrdinalIgnoreCase))
                captured = TryParseTimestamp(value);
        }

        public GalleryObservationHint? ToHint() =>
            creator is null && title is null && source is null && !captured.HasValue
                ? null
                : new GalleryObservationHint(Creator: creator, SourceUri: source, Caption: title, CapturedAt: captured);
    }

    private static string? FirstString(JsonElement obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var value = prop.GetString()?.Trim();
                if (!string.IsNullOrEmpty(value))
                    return value;
            }
        }
        return null;
    }

    private static List<string> ReadStringList(JsonElement obj, string key)
    {
        var list = new List<string>();
        if (!obj.TryGetProperty(key, out var prop))
            return list;
        if (prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    list.Add(item.GetString()!.Trim());
            }
        }
        else if (prop.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(prop.GetString()))
        {
            foreach (var token in prop.GetString()!.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries))
                list.Add(token.Trim());
        }
        return list;
    }

    private static DateTimeOffset? TryParseTimestamp(string? raw) =>
        !string.IsNullOrWhiteSpace(raw)
        && DateTimeOffset.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed
        )
            ? parsed
            : null;

    private static IReadOnlyList<string>? MergeTags(IReadOnlyList<string>? first, IReadOnlyList<string>? second)
    {
        if (first is null or { Count: 0 })
            return second;
        if (second is null or { Count: 0 })
            return first;
        return first.Concat(second).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
