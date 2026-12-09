using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class ConnectAccountDrawerViewModel(GamesWorkspaceContext context, GameAccountProvider provider)
    : GameDrawerViewModel(context)
{
    public string Title => "Connect " + LibraryText.Name(provider.Id);
    public bool UsesToken => provider.UsesToken;
    public string CredentialLabel => provider.CredentialLabel;
    public string SubmitText => provider.Id is "steam" ? "Continue in browser" : "Connect account";
    public string Description =>
        provider.Id switch
        {
            "steam" when UsesToken =>
                "Enter your Steam Web API key, then verify your account in Steam’s browser sign-in. Your library will sync after connecting.",
            "steam" => "Verify your account in Steam’s browser sign-in. Your library will sync after connecting.",
            "vndb" =>
                "Use a VNDB personal token with listread permission to include private entries. Choose Sync after connecting to import your collection.",
            _ => "Use a personal access token from your "
                + LibraryText.Name(provider.Id)
                + " account. Choose Sync after connecting to import your collection.",
        };

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string secret = string.Empty;

    [ObservableProperty]
    private bool awaitingBrowser;

    private bool CanSubmit() => !UsesToken || !string.IsNullOrWhiteSpace(Secret);

    [RelayCommand]
    private Task OpenTokenSettingsAsync(CancellationToken token) =>
        ExecuteTrackedAsync(_ => Context.Platform.OpenExternalUriAsync(provider.SignInPage), token);

    [RelayCommand(CanExecute = nameof(CanSubmit), IncludeCancelCommand = true)]
    private Task SubmitAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async ct =>
            {
                try
                {
                    var origin = await GameAccountSignIn.ConnectAsync(
                        Context,
                        provider,
                        Secret,
                        () => AwaitingBrowser = true,
                        ct
                    );
                    await Context.RefreshAsync(null);
                    Secret = string.Empty;
                    Context.Toasts.Show(
                        provider.SyncOnConnect
                            ? "Connected and synchronized " + origin.Label + "."
                            : "Connected " + origin.Label + ". Choose Sync to import the collection."
                    );
                    Context.CloseDrawer();
                }
                catch
                {
                    await Context.RefreshAsync(null);
                    throw;
                }
                finally
                {
                    AwaitingBrowser = false;
                }
            },
            token
        );
}
