using System.Net;
using System.Net.Sockets;

namespace AsaServerControl.Core;

/// <summary>RCON endpoints and conservative separation of remote/local process actions.</summary>
public static class RconTarget
{
    public const string DefaultHost = "127.0.0.1";

    public static string NormalizeHost(string? input)
    {
        if (!TryNormalizeHost(input, out string host))
            throw new ArgumentException("Enter a valid IP address or computer name, without a URL, path or port.");
        return host;
    }

    public static bool TryNormalizeHost(string? input, out string host)
    {
        host = "";
        string value = (input ?? "").Trim();
        if (value.Length is < 1 or > 253 || value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            return false;

        // Make localhost deterministic; never send its password to a DNS override.
        if (value.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("localhost.", StringComparison.OrdinalIgnoreCase))
        {
            host = DefaultHost;
            return true;
        }

        bool bracketed = value.StartsWith('[') && value.EndsWith(']');
        string raw = bracketed ? value[1..^1] : value;
        if (IPAddress.TryParse(raw, out IPAddress? address))
        {
            if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ||
                address.Equals(IPAddress.Broadcast) || address.IsIPv6Multicast)
                return false;
            // Reject ambiguous shortened/numeric or octal IPv4 representations.
            if (address.AddressFamily == AddressFamily.InterNetwork &&
                (bracketed || address.ToString() != raw))
                return false;
            host = address.ToString();
            return true;
        }
        if (bracketed || raw.Any(c => c is '/' or '\\' or ':' or '@' or '[' or ']' or '?' or '#') ||
            raw.All(c => char.IsAsciiDigit(c) || c == '.') ||
            Uri.CheckHostName(raw) != UriHostNameType.Dns)
            return false;
        host = raw.ToLowerInvariant();
        return true;
    }

    public static bool IsLoopbackAddress(IPAddress? address)
    {
        if (address is null) return false;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return IPAddress.IsLoopback(address);
    }

    public static bool IsLoopbackHost(string? input) =>
        TryNormalizeHost(input, out string host) &&
        IPAddress.TryParse(host, out IPAddress? address) && IsLoopbackAddress(address);

    public static string DisplayEndpoint(string host, int port) =>
        host.Contains(':') ? $"[{host}]:{port}" : $"{host}:{port}";
}
