namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal sealed record Category(string Title, string Purpose, Sample[] Samples, bool Architecture = false)
{
    public string Family => Architecture ? "Architecture & domain" : "Universal components";
}
