using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class SignInViewModel(WorkspaceConnectionManager connection, RunDesktopOperation run)
    : DesktopViewModel(run)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string endpoint = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string username = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string password = string.Empty;

    [ObservableProperty]
    private string? endpointError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private bool canEditEndpoint = true;

    partial void OnEndpointChanged(string value)
    {
        Password = string.Empty;
        EndpointError = null;
        if (string.IsNullOrWhiteSpace(value))
            return;
        try
        {
            WorkspaceConnectionManager.ValidateEndpoint(value);
        }
        catch (ArgumentException)
        {
            EndpointError = "Enter a valid HTTPS server URL without credentials, a query, or a fragment.";
        }
    }

    private bool CanSignIn() =>
        !string.IsNullOrWhiteSpace(Username)
        && Password.Length > 0
        && (!CanEditEndpoint || !string.IsNullOrWhiteSpace(Endpoint) && EndpointError is null);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private Task SignInAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            var secret = Password;
            Password = string.Empty;
            try
            {
                if (CanEditEndpoint)
                    await connection.ConnectRemoteAsync(Endpoint.Trim(), token);
                await connection.SignInAsync(Username.Trim(), secret, token);
            }
            catch (SessionApiException error) when (error.StatusCode == (int)HttpStatusCode.Unauthorized)
            {
                ErrorMessage = "The username or password is incorrect. Try again.";
            }
            catch (AccessRequiredException)
            {
                ErrorMessage = "The username or password is incorrect. Try again.";
            }
            catch (HttpRequestException error)
            {
                ErrorMessage =
                    $"Could not connect to the server. Check the address, network, and certificate. {error.Message}";
            }
            finally
            {
                Password = string.Empty;
            }
        });
}
