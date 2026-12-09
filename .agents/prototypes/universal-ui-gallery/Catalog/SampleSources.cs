using System.Reflection;

namespace LazyTuiHub.UniversalUi.Gallery.Catalog;

internal static class SampleSources
{
    internal static string Read(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Gallery.Sources." + name);
        if (stream is null)
            throw new InvalidOperationException("Embedded sample source was not found: " + name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
