namespace WorkOrders.Application;

/// <summary>
/// Times are stored in UTC. "Today" and "the orders of 29 March" mean the day at the company,
/// so this class turns a company day into UTC times.
/// </summary>
public sealed class CompanyTime(TimeProvider time, TimeZoneInfo zone)
{
    /// <summary>The name of the zone, like "Europe/Berlin", for a query that needs the day at the company.</summary>
    public string ZoneName => zone.Id;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);

    /// <summary>The Monday of the week of this day.</summary>
    public DateOnly StartOfWeek(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>
    /// Midnight at the company, as a UTC time. A day runs from its start to the start of the next day.
    /// That is not always 24 hours: the day the clock changes has 23 or 25.
    /// </summary>
    public DateTimeOffset StartOf(DateOnly day) => At(day, TimeOnly.MinValue);

    /// <summary>A time of day at the company, as a UTC time.</summary>
    public DateTimeOffset At(DateOnly day, TimeOnly timeOfDay)
    {
        var local = day.ToDateTime(timeOfDay);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    /// <summary>What the clock at the company shows at this moment.</summary>
    public DateTime ClockAt(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, zone).DateTime;
}
