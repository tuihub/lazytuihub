namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;

internal sealed record NavigationChoice(string Title, UniversalSymbol Icon)
{
    public override string ToString() => Title;
}
