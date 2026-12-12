using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LazyTuiHub.Tests;

internal static class TestTls
{
    public static X509Certificate2 CreateLocalCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-1), now.AddDays(1));
    }

    public static HttpClientHandler CreateTrustedHandler(X509Certificate2 certificate) =>
        new() { ServerCertificateCustomValidationCallback = (_, remote, _, _) => certificate.Equals(remote) };

    public static HttpClient CreateClient(Uri endpoint, X509Certificate2 certificate) =>
        new(CreateTrustedHandler(certificate)) { BaseAddress = endpoint };
}
