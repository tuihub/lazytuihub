using System.Net;
using System.Text;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.TransferFixture;

internal sealed class CatalogFixture : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        if (registration.Configuration.GetValue<bool>("Review:OfflineAccount"))
            registration.Services.AddSingleton(_ => new HttpClient(
                new OfflineAccount { CheckCertificateRevocationList = true, AllowAutoRedirect = false }
            ));
    }

    private sealed class OfflineAccount : HttpClientHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (request.RequestUri?.IsLoopback == true)
                return base.SendAsync(request, cancellationToken);
            var json = request.RequestUri?.AbsoluteUri switch
            {
                "https://api.bgm.tv/v0/me" => """{"id":42,"username":"reader","nickname":"Reader"}""",
                "https://api.bgm.tv/v0/users/reader/collections?subject_type=4&limit=50&offset=0" =>
                    """{"total":1,"data":[{"subject_id":13,"type":3,"subject":{"name":"CLANNAD"}}]}""",
                _ => throw new InvalidOperationException(
                    $"The review has no account response for {request.RequestUri}."
                ),
            };
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                }
            );
        }
    }
}
