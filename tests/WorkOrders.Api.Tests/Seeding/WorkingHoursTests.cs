using WorkOrders.Api.Tests.Time;
using WorkOrders.Application;
using WorkOrders.Infrastructure.Seeding;

namespace WorkOrders.Api.Tests.Seeding;

/// <summary>Berlin is one hour ahead of UTC in March, so 08:00 to 18:00 there is 07:00 to 17:00 UTC.</summary>
public sealed class WorkingHoursTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Theory]
    [InlineData("2026-03-10T10:30:00Z", "2026-03-10T10:30:00Z")]
    [InlineData("2026-03-10T05:30:00Z", "2026-03-09T17:00:00Z")]
    [InlineData("2026-03-10T07:29:00Z", "2026-03-09T17:00:00Z")]
    [InlineData("2026-03-10T07:30:00Z", "2026-03-10T07:30:00Z")]
    [InlineData("2026-03-10T21:15:00Z", "2026-03-10T17:00:00Z")]
    public void The_latest_moment_is_now_or_the_last_closing_time(string now, string latest)
    {
        var hours = HoursAt(now);

        Assert.Equal(DateTimeOffset.Parse(latest), hours.Latest);
    }

    [Fact]
    public void A_moment_in_the_working_hours_stays()
    {
        var hours = HoursAt("2026-03-20T12:00:00Z");
        var at = DateTimeOffset.Parse("2026-03-10T09:45:00Z");

        Assert.Equal(at, hours.Within(at, minutesAfterOpening: 90));
    }

    [Fact]
    public void A_moment_before_opening_moves_into_the_same_day()
    {
        var hours = HoursAt("2026-03-20T12:00:00Z");

        var moved = hours.Within(DateTimeOffset.Parse("2026-03-10T04:00:00Z"), minutesAfterOpening: 90);

        Assert.Equal(DateTimeOffset.Parse("2026-03-10T08:30:00Z"), moved);
    }

    [Theory]
    [InlineData("2026-03-10T17:01:00Z")]
    [InlineData("2026-03-10T22:30:00Z")]
    public void A_moment_after_closing_moves_to_the_next_morning(string evening)
    {
        var hours = HoursAt("2026-03-20T12:00:00Z");

        var moved = hours.Within(DateTimeOffset.Parse(evening), minutesAfterOpening: 90);

        Assert.Equal(DateTimeOffset.Parse("2026-03-11T08:30:00Z"), moved);
    }

    /// <summary>The next morning has not come yet, so the last closing time is as late as it gets.</summary>
    [Fact]
    public void A_moment_after_the_last_closing_time_stops_there()
    {
        var hours = HoursAt("2026-03-10T21:15:00Z");

        var moved = hours.Within(DateTimeOffset.Parse("2026-03-10T19:00:00Z"), minutesAfterOpening: 90);

        Assert.Equal(DateTimeOffset.Parse("2026-03-10T17:00:00Z"), moved);
    }

    [Fact]
    public void A_time_of_day_later_than_now_stops_at_now()
    {
        var hours = HoursAt("2026-03-10T10:30:00Z");

        var at = hours.On(new DateOnly(2026, 3, 10), minutesAfterOpening: 300);

        Assert.Equal(DateTimeOffset.Parse("2026-03-10T10:30:00Z"), at);
    }

    private static WorkingHours HoursAt(string now)
    {
        var moment = DateTimeOffset.Parse(now);
        return new WorkingHours(new CompanyTime(new FixedTime(moment), Berlin), moment);
    }
}
