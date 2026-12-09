using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using LazyTuiHub.Desktop;
using LazyTuiHub.Desktop.Connection;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Sdk.Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed partial class DesktopTests
{
    [Fact]
    public Task NoWorkspaceIsOpenedUntilChosenAndSwitchingDrainsItsOperations() =>
        RunUiAsync(async () =>
        {
            using var workspace = new PluginWorkspace();
            var token = TestContext.Current.CancellationToken;
            await using var connection = new WorkspaceConnectionManager(
                (args, configure) => ApplicationHost.CreateDesktop(args, configure),
                ConnectionOptions(workspace),
                _ => { }
            );
            await connection.InitializeAsync(token);
            Assert.Equal(WorkspaceConnectionState.Unconnected, connection.State);
            Assert.Null(connection.Current);
            Assert.False(File.Exists(workspace.Database));

            await connection.OpenLocalAsync(workspace.Database, token);
            Assert.Equal(WorkspaceConnectionState.Connected, connection.State);
            var opened = Assert.IsType<ConnectedWorkspace>(connection.Current);
            Assert.Equal(Path.GetFullPath(workspace.Database), opened.Target);
            var modules = opened
                .Services.GetServices<DesktopModuleDescriptor>()
                .OrderBy(module => module.Options.Order)
                .ToArray();
            Assert.Equal(new[] { "Reader", "Games" }, modules.Select(module => module.Title));
            var game = opened.Services.GetRequiredService<GameLibrary>().Add("Saved in the chosen workspace");
            var session = opened.Services.GetRequiredService<DesktopSession>();
            var cancelled = false;
            var pending = session.RunAsync(async stop =>
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, stop);
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                    cancelled = true;
                }
            });
            await connection.SwitchWorkspaceAsync(token);
            Assert.True(cancelled);
            Assert.True(pending.IsCompletedSuccessfully);
            Assert.Equal(WorkspaceConnectionState.Unconnected, connection.State);
            Assert.Null(connection.Current);
            await connection.OpenLocalAsync(workspace.Database, token);
            Assert.Contains(connection.Current!.Services.GetRequiredService<GameLibrary>().Shelf(), item =>
                item.Id == game.Id
            );
        });

    [Fact]
    public Task RemoteAuthenticationAndReconnectKeepTheActiveWorkspace() =>
        RunUiAsync(async () =>
        {
            using var workspace = new PluginWorkspace();
            using var certificate = ConnectionCertificate();
            var certificateFile = Path.Combine(workspace.DirectoryPath, "desktop-loopback.pfx");
            const string password = "local fixture password";
            var token = TestContext.Current.CancellationToken;
            await File.WriteAllBytesAsync(certificateFile, certificate.Export(X509ContentType.Pkcs12, password), token);
            await using var server = ApplicationHost.Create([
                "--plugin-directory",
                workspace.Plugins,
                "--Logging:LogLevel:Default=None",
                "--Access:Enabled=true",
                "--Access:AdminUser=desktop-user",
                $"--Access:AdminPassword={password}",
                $"--database={workspace.Database}",
                "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
                $"--Kestrel:Endpoints:Main:Certificate:Path={certificateFile}",
                $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
            ]);
            await server.StartAsync(token);
            var interrupted = false;
            var window = DesktopLauncher.CreateWindow(
                [.. ConnectionOptions(workspace), "--endpoint", server.Urls.Single()],
                (args, configure) =>
                    ApplicationHost.CreateDesktop(args, configure, () =>
                        new DesktopConnectionTransport(
                            new HttpClientHandler
                            {
                                ServerCertificateCustomValidationCallback = (_, actual, _, _) =>
                                    certificate.Equals(actual),
                            },
                            () => interrupted
                        )
                    ),
                Assert.IsType<DesktopApp>(Application.Current).Appearance
            );
            var root = Assert.IsType<AppShellViewModel>(window.DataContext);
            var driver = new DesktopUiDriver(window, token);
            window.Show();
            try
            {
                await root.InitializeAsync();
                await driver.SettleAsync();
                Assert.Same(root.Connection, root.CurrentContent);
                Assert.True(root.Connection.IsLocked);
                var login = root.Connection.SignIn;
                await driver.TypeAsync(DesktopUiDriver.Named<TextBox>(window, "Username"), "desktop-user");
                await driver.TypeAsync(DesktopUiDriver.Named<TextBox>(window, "Password"), "incorrect");
                await driver.ClickAsync(DesktopUiDriver.Named<Button>(window, "Sign in"));
                await login.SignInCommand.ExecutionTask!;
                Assert.Contains("incorrect", login.ErrorMessage);
                Assert.Equal("desktop-user", login.Username);
                Assert.Equal(server.Urls.Single(), login.Endpoint.TrimEnd('/'));
                Assert.Empty(login.Password);
                await driver.TypeAsync(DesktopUiDriver.Named<TextBox>(window, "Password"), password);
                await driver.ClickAsync(DesktopUiDriver.Named<Button>(window, "Sign in"));
                await login.SignInCommand.ExecutionTask!;
                await driver.UntilAsync(
                    () => root.Workspace?.ActiveContent is not null,
                    "Successful remote login loads the permitted Reader module."
                );
                var shell = root.Workspace!;
                var connection = shell.Connections;
                Assert.Equal(WorkspaceConnectionState.Connected, connection.State);
                Assert.Equal("desktop-user", connection.Username);
                Assert.NotEmpty(connection.Account);
                Assert.True(connection.Expires > DateTimeOffset.UtcNow);
                Assert.Equal("Reader", Assert.Single(shell.Navigation).Title);
                var content = shell.ActiveContent;
                interrupted = true;
                await Assert.ThrowsAsync<HttpRequestException>(() => connection.ReconnectAsync(token));
                await driver.SettleAsync();
                Assert.True(connection.IsInterrupted);
                Assert.Equal(WorkspaceConnectionState.Connected, connection.State);
                Assert.Same(shell, root.Workspace);
                Assert.Same(content, root.Workspace!.ActiveContent);
                interrupted = false;
                await connection.ReconnectAsync(token);
                Assert.False(connection.IsInterrupted);
                Assert.Same(content, root.Workspace.ActiveContent);
                await driver.CaptureAsync("remote-reader-reconnected");
                var previous = connection.Current!;
                await workspace.SuccessAsync(
                    "access",
                    "create-user",
                    "--Access:Enabled=true",
                    $"--Access:Session={previous.Session!.Token}",
                    "--username=another-reader",
                    $"--Access:Password={password}"
                );
                var relogin = previous
                    .Services.GetRequiredService<CapabilityCatalog>()
                    .Get("access")
                    .Actions.Single(action => action.Name == "login");
                await previous
                    .Services.GetRequiredService<DesktopSession>()
                    .RunAsync(stop =>
                        relogin.InvokeAsync(
                            _ => "another-reader",
                            _ => password,
                            new InteractionOutput(_ => { }, _ => { }),
                            stop
                        )
                    );
                await driver.UntilAsync(
                    () =>
                        connection.State == WorkspaceConnectionState.Connected
                        && connection.Username == "another-reader"
                        && root.Workspace?.ActiveContent is not null,
                    "A capability login replaces the previous account's workspace and cached views."
                );
                Assert.NotSame(previous, connection.Current);
                Assert.NotSame(shell, root.Workspace);
                Assert.NotSame(content, root.Workspace!.ActiveContent);
                await connection.SignOutAsync(token);
                Assert.Equal(WorkspaceConnectionState.AuthenticationRequired, connection.State);
                Assert.Null(connection.Current!.Session!.Token);
                Assert.Same(root.Connection, root.CurrentContent);
            }
            finally
            {
                window.Close();
                await driver.UntilAsync(() => !window.IsVisible, "The remote shell closes its session before exiting.");
            }
        });

    private static string[] ConnectionOptions(PluginWorkspace workspace) =>
        ["--plugin-directory", workspace.Plugins, "--demo=true", "--Logging:LogLevel:Default=None"];

    private static X509Certificate2 ConnectionCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}

internal sealed class DesktopConnectionTransport(HttpMessageHandler inner, Func<bool> interrupted)
    : DelegatingHandler(inner)
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) =>
        interrupted()
            ? throw new HttpRequestException("The fixture connection is interrupted.")
            : base.SendAsync(request, cancellationToken);
}
