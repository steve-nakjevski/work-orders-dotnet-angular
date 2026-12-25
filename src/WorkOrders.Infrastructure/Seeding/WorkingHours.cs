using WorkOrders.Application;

namespace WorkOrders.Infrastructure.Seeding;

/// <summary>
/// The sample shop works from 8 to 18 at the company.
/// Nothing in the sample data happens outside these hours or in the future.
/// </summary>
internal sealed class WorkingHours(CompanyTime company, DateTimeOffset now)
{
    public const int Minutes = 10 * 60;

    /// <summary>
    /// The minutes at the start of a day that still count as closed.
    /// They leave room before <see cref="Latest"/> for the steps of an order.
    /// </summary>
    public const int QuietStart = 30;

    private static readonly TimeOnly Opens = new(8, 0);
    private static readonly TimeOnly Closes = new(18, 0);

    /// <summary>The last moment at which something can have happened: now, or the last closing time.</summary>
    public DateTimeOffset Latest { get; } = LatestAt(company, now);

    public DateTimeOffset On(DateOnly day, int minutesAfterOpening)
    {
        var at = company.At(day, Opens.AddMinutes(minutesAfterOpening));
        return at > Latest ? Latest : at;
    }

    /// <summary>A moment in the evening or at night moves to the next working day.</summary>
    public DateTimeOffset Within(DateTimeOffset at, int minutesAfterOpening)
    {
        var clock = company.ClockAt(at);
        var day = DateOnly.FromDateTime(clock);
        var timeOfDay = TimeOnly.FromDateTime(clock);
        if (timeOfDay < Opens)
        {
            return On(day, minutesAfterOpening);
        }

        if (timeOfDay > Closes)
        {
            return On(day.AddDays(1), minutesAfterOpening);
        }

        return at > Latest ? Latest : at;
    }

    private static DateTimeOffset LatestAt(CompanyTime company, DateTimeOffset now)
    {
        var clock = company.ClockAt(now);
        var day = DateOnly.FromDateTime(clock);
        var timeOfDay = TimeOnly.FromDateTime(clock);
        if (timeOfDay < Opens.AddMinutes(QuietStart))
        {
            return company.At(day.AddDays(-1), Closes);
        }

        return timeOfDay > Closes ? company.At(day, Closes) : now;
    }
}
