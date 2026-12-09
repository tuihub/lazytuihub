using System.Windows.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GameObservationViewModel(GameAvailability Entry, bool CanReassign, ICommand ReassignCommand)
{
    public string Title => Entry.Label;
    public string Detail => LibraryText.Name(Entry.Provider) + " · " + Entry.Status + " · " + Entry.SourceId;
    public string Evidence => GameNames.DescribeInstallation(Entry.Installation);
    public string Activity => GameNames.DescribeActivity(Entry.Activity);
}
