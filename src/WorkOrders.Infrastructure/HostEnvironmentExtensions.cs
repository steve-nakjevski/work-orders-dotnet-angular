using Microsoft.Extensions.Hosting;

namespace WorkOrders.Infrastructure;

public static class HostEnvironmentExtensions
{
    /// <summary>
    /// Development and Demo run on one machine over plain http with invented data.
    /// Only there the app applies migrations at start, adds the sample data and sends cookies without Secure.
    /// </summary>
    public static bool IsDevelopmentOrDemo(this IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Demo");
}
