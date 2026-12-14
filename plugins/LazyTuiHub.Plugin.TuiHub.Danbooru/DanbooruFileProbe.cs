using System.Text.RegularExpressions;
using LazyTuiHub.Plugin.TuiHub.Gallery;

namespace LazyTuiHub.Plugin.TuiHub.Danbooru;

internal sealed partial class DanbooruFileProbe : IGallerySourceProbe
{
    private const int ProbeOrder = 40;

    public int Order => ProbeOrder;

    public GalleryObservationHint? Inspect(string scanRoot, FileInfo file)
    {
        var stem = Path.GetFileNameWithoutExtension(file.Name);
        var idMatch = PostIdPattern().Match(stem);
        if (idMatch.Success)
        {
            return new GalleryObservationHint(
                Provider: "danbooru",
                ExternalId: idMatch.Groups["id"].Value,
                Category: "Artwork"
            );
        }

        var drawnBy = DrawnByPattern().Match(stem);
        if (drawnBy.Success)
        {
            var creator = drawnBy.Groups["artist"].Value.Replace('_', ' ').Trim();
            if (creator.Length > 0)
                return new GalleryObservationHint(Provider: "danbooru", Category: "Artwork", Creator: creator);
        }

        return null;
    }

    [GeneratedRegex(
        @"\Adanbooru_(?<id>\d{4,10})(?:_|\z)",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex PostIdPattern();

    [GeneratedRegex(
        @"drawn_by_(?<artist>[a-z0-9_\-\(\)]+?)__[0-9a-f]{32}\z",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex DrawnByPattern();
}
