using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal static class FileProbe
{
    public static string? Match(SignatureDirectory directory, JsonElement probe, string? stem, string? project)
    {
        if (probe.ValueKind == JsonValueKind.String)
            return directory.Matches(probe.GetString()!, stem, project).Select(directory.Relative).FirstOrDefault();
        if (probe.TryGetProperty("any", out var choices))
            return choices
                .EnumerateArray()
                .Select(choice => Match(directory, choice, stem, project))
                .FirstOrDefault(hit => hit is not null);
        var matches = directory.Matches(probe.GetProperty("path").GetString()!, stem, project);
        if (probe.TryGetProperty("magic", out var hex))
        {
            var bytes = Convert.FromHexString(hex.GetString()!);
            var offset = probe.TryGetProperty("offset", out var value) ? value.GetInt64() : 0;
            matches = matches.OfType<FileInfo>().Where(file => HasBytes(file, bytes, offset));
        }
        return matches.Select(directory.Relative).FirstOrDefault();
    }

    public static string[]? All(
        SignatureDirectory directory,
        JsonElement[]? probes,
        string? stem = null,
        string? project = null
    )
    {
        var result = new List<string>();
        foreach (var probe in probes ?? [])
        {
            if (Match(directory, probe, stem, project) is not { } hit)
                return null;
            result.Add(hit);
        }
        return result.ToArray();
    }

    private static bool HasBytes(FileInfo file, byte[] bytes, long offset)
    {
        using var input = file.OpenRead();
        input.Position = offset;
        var prefix = new byte[bytes.Length];
        return input.ReadAtLeast(prefix, prefix.Length, throwOnEndOfStream: false) == prefix.Length
            && prefix.AsSpan().SequenceEqual(bytes);
    }
}
