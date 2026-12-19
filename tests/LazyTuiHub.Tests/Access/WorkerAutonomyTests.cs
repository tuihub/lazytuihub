using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using LazyTuiHub.Client;
using LazyTuiHub.Examples;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class WorkerAutonomyTests
{
    private const string Admin = "admin";
    private const string Guest = "guest";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WorkerWithoutAccessEnabledExecutesAllowedSpacesAndRejectsDisallowedSpaces()
    {
        using var workspace = new PluginWorkspace();
        using var certificate = TestTls.CreateLocalCertificate();
        var password = Guid.NewGuid().ToString("N");
        var peerSecret = Guid.NewGuid().ToString("N");
        var certFile = Path.Combine(workspace.DirectoryPath, "worker-autonomy.pfx");
        await File.WriteAllBytesAsync(certFile, certificate.Export(X509ContentType.Pkcs12, password), Token);

        var fixtureBuilder = WebApplication.CreateBuilder();
        fixtureBuilder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var fixture = fixtureBuilder.Build();
        fixture.MapGet("/feed", () => Results.Text(RssFixture.FeedXml, "application/rss+xml"));
        await fixture.StartAsync(Token);

        await using var worker = ApplicationHost.Create([
            "--worker=true",
            "--urls=http://127.0.0.1:0",
            $"--config={workspace.Config}",
            $"--workspace={Path.Combine(workspace.DirectoryPath, "worker")}",
            "--Cluster:Id=autonomy-worker",
            $"--Cluster:Token={peerSecret}",
            "--Cluster:AllowInsecureHttp=true",
            "--Cluster:Export:0=builtin.http-fetch",
            "--Cluster:Export:1=rss.parse",
            $"--Cluster:AllowedSpaces:0={ResourceAccess.LocalSpace}",
            $"--Cluster:FetchOrigins:0={new Uri(fixture.Urls.Single()).GetLeftPart(UriPartial.Authority)}",
        ]);
        await worker.StartAsync(Token);

        await using var primary = ApplicationHost.Create([
            "--Access:Enabled=true",
            $"--Access:AdminUser={Admin}",
            $"--Access:AdminPassword={password}",
            $"--config={workspace.Config}",
            $"--plugin-directory={workspace.Plugins}",
            "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Main:Certificate:Path={certFile}",
            $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
            "--Cluster:Id=primary",
            "--Cluster:Resources:0=workspace.primary",
            "--Cluster:AllowInsecureHttp=true",
            $"--Cluster:Peers:0:Url={worker.Urls.Single()}",
            $"--Cluster:Peers:0:Token={peerSecret}",
        ]);
        await primary.StartAsync(Token);

        try
        {
            var endpoint = new Uri(primary.Urls.Single());
            using var adminClient = TestTls.CreateClient(endpoint, certificate);
            var adminSession = await new SessionHttpClient(adminClient).AuthenticateUserAsync(
                new() { Username = Admin, Password = password },
                Token
            );
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                adminSession.Token
            );
            Assert.Equal(ResourceAccess.LocalSpace, adminSession.Space);

            using var addGuest = await adminClient.PostAsJsonAsync(
                "/api/v1/access:addAccessUser",
                new { username = Guest, password },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, addGuest.StatusCode);

            using var assignDevice = await adminClient.PostAsJsonAsync(
                "/api/v1/access:assignDeviceOwner",
                new { device = "autonomy-worker", username = Admin },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, assignDevice.StatusCode);

            using var grantDevice = await adminClient.PostAsJsonAsync(
                "/api/v1/access:configureAccessGrant",
                new
                {
                    username = Guest,
                    uri = ResourceUri.DeviceJobs("autonomy-worker"),
                    mode = "write",
                },
                Token
            );
            Assert.Equal(HttpStatusCode.OK, grantDevice.StatusCode);

            var feedUri = new Uri(new Uri(fixture.Urls.Single()), "/feed").AbsoluteUri;
            var adminRss = new RssHttpClient(adminClient);
            var adminFeed = await adminRss.CreateFeedAsync(
                new() { Uri = feedUri },
                Guid.NewGuid().ToString("D"),
                Guid.NewGuid().ToString("D"),
                Token
            );
            await adminRss.RefreshFeedAsync(adminFeed.Name.Split('/')[1], new() { Name = adminFeed.Name }, Token);

            using var guestClient = TestTls.CreateClient(endpoint, certificate);
            var guestSession = await new SessionHttpClient(guestClient).AuthenticateUserAsync(
                new() { Username = Guest, Password = password },
                Token
            );
            guestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                guestSession.Token
            );
            Assert.NotEqual(ResourceAccess.LocalSpace, guestSession.Space);

            var guestRss = new RssHttpClient(guestClient);
            var guestFeed = await guestRss.CreateFeedAsync(
                new() { Uri = feedUri },
                Guid.NewGuid().ToString("D"),
                Guid.NewGuid().ToString("D"),
                Token
            );
            var rejected = await Assert.ThrowsAsync<RssApiException>(() =>
                guestRss.RefreshFeedAsync(guestFeed.Name.Split('/')[1], new() { Name = guestFeed.Name }, Token)
            );
            Assert.True(
                rejected.StatusCode
                    is (int)HttpStatusCode.BadRequest
                        or (int)HttpStatusCode.InternalServerError
                        or (int)HttpStatusCode.Forbidden,
                $"Expected worker rejection for disallowed space, got HTTP {rejected.StatusCode}: {rejected.Response}"
            );
        }
        finally
        {
            await primary.StopAsync(CancellationToken.None);
            await worker.StopAsync(CancellationToken.None);
            await fixture.StopAsync(CancellationToken.None);
        }
    }
}
