using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace LazyTuiHub.Access;

internal readonly struct CidrNetwork
{
    private readonly byte[] networkBytes;
    private readonly int prefixLength;
    private readonly AddressFamily family;

    private CidrNetwork(byte[] networkBytes, int prefixLength, AddressFamily family)
    {
        this.networkBytes = networkBytes;
        this.prefixLength = prefixLength;
        this.family = family;
    }

    public static CidrNetwork Parse(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var trimmed = value.Trim();
        var slash = trimmed.IndexOf('/', StringComparison.Ordinal);
        var addressPart = slash >= 0 ? trimmed[..slash] : trimmed;
        if (!IPAddress.TryParse(addressPart, out var parsed))
            throw new FormatException($"Invalid IP or CIDR entry '{value}'.");
        var address = Normalize(parsed);
        var bytes = address.GetAddressBytes();
        var maxBits = bytes.Length * 8;
        var prefix = maxBits;
        if (
            slash >= 0
            && (
                !int.TryParse(trimmed[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out prefix)
                || prefix < 0
                || prefix > maxBits
            )
        )
            throw new FormatException($"Invalid CIDR prefix length in '{value}'.");
        return new(bytes, prefix, address.AddressFamily);
    }

    public bool Contains(IPAddress candidate)
    {
        var normalized = Normalize(candidate);
        if (normalized.AddressFamily != family)
            return false;
        var bytes = normalized.GetAddressBytes();
        var fullBytes = prefixLength / 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (bytes[i] != networkBytes[i])
                return false;
        }
        var remainder = prefixLength % 8;
        if (remainder == 0)
            return true;
        var mask = (byte)(0xFF << (8 - remainder));
        return (bytes[fullBytes] & mask) == (networkBytes[fullBytes] & mask);
    }

    private static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
