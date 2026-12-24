using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace WorkOrders.Api;

internal static class ForwardedHeaders
{
    private const string Setting = "ForwardedHeaders:KnownProxies";

    /// <summary>
    /// Behind a reverse proxy every request comes from the proxy's address, and the proxy writes the
    /// visitor's address into X-Forwarded-For. Anyone can send that header, so it is read only when the
    /// request comes from an address named in the setting. Without the setting it is never read.
    /// </summary>
    public static void UseForwardedHeadersFromKnownProxies(this WebApplication app)
    {
        var proxies = (app.Configuration.GetSection(Setting).Get<string[]>() ?? []).Select(Parse).ToList();
        if (proxies.Count == 0)
        {
            return;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders =
                Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
        };

        // The defaults trust this machine. Only the named addresses should count.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var proxy in proxies)
        {
            options.KnownProxies.Add(proxy);
        }

        app.UseForwardedHeaders(options);
    }

    private static IPAddress Parse(string value) =>
        IPAddress.TryParse(value, out var address)
            ? address
            : throw new InvalidOperationException(
                $"The setting '{Setting}' has the value '{value}'. Use the IP addresses of the reverse proxies, like '10.0.0.5'.");
}
