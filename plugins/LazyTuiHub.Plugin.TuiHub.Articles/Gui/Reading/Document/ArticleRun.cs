namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed record ArticleRun(
    string Text,
    bool Bold = false,
    bool Italic = false,
    bool Code = false,
    Uri? Link = null
);
