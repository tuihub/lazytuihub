namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed record FeedChoice(string Name, string Title, bool CanManage = false)
{
    public override string ToString() => Title;
}
