namespace WorkOrders.Api;

internal static class CompanyTimeZone
{
    private const string Setting = "Company:TimeZone";

    /// <summary>
    /// .NET also takes Windows names like "W. Europe Standard Time". PostgreSQL knows only names like
    /// "Europe/Berlin", and the monthly report hands the name to it. So a wrong name stops the app at
    /// startup, not the first report.
    /// </summary>
    public static TimeZoneInfo Read(IConfiguration configuration)
    {
        var name = configuration[Setting] ?? "Europe/Berlin";

        if (TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone) && zone.HasIanaId)
        {
            return zone;
        }

        throw new InvalidOperationException(
            $"The setting '{Setting}' is '{name}'. Use the name of a time zone as PostgreSQL knows it, like 'Europe/Berlin'.");
    }
}
