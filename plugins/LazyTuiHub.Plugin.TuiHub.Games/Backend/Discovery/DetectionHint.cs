using System.Globalization;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record DetectionHint(
    string Id,
    string Provider,
    string Kind,
    string[]? Paths = null,
    string[]? Ignore = null
)
{
    public string? Read(SignatureDirectory directory)
    {
        if (Kind is not "uint-line" || Paths is null)
            return null;
        foreach (var file in Paths.SelectMany(pattern => directory.Matches(pattern)).OfType<FileInfo>())
        {
            var value = File.ReadLines(file.FullName).FirstOrDefault();
            if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0)
                continue;
            var text = id.ToString(CultureInfo.InvariantCulture);
            if (Ignore?.Contains(text, StringComparer.Ordinal) != true)
                return text;
        }
        return null;
    }
}
