namespace WorkOrders.Application;

/// <summary>
/// Times are stored in UTC. "Today" and "the orders of 29 March" mean the day at the company,
/// so this class turns a company day into UTC times.
/// </summary>
public sealed class CompanyTime(TimeProvider time, TimeZoneInfo zone)
{
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);

    /// <summary>
    /// Midnight at the company, as a UTC time. A day runs from its start to the start of the next day.
    /// That is not always 24 hours: the day the clock changes has 23 or 25.
    /// </summary>
    public DateTimeOffset StartOf(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).ToUniversalTime();
    }
}
