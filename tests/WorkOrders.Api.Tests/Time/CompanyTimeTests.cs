using WorkOrders.Application;

namespace WorkOrders.Api.Tests.Time;

public sealed class CompanyTimeTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Theory]
    [InlineData("2026-01-15T22:59:00Z", "2026-01-15")]
    [InlineData("2026-01-15T23:00:00Z", "2026-01-16")]
    [InlineData("2026-07-01T21:59:00Z", "2026-07-01")]
    [InlineData("2026-07-01T22:00:00Z", "2026-07-02")]
    public void Today_is_the_date_in_the_company_time_zone(string now, string today)
    {
        var time = new CompanyTime(new FixedTime(DateTimeOffset.Parse(now)), Berlin);

        Assert.Equal(DateOnly.Parse(today), time.Today);
    }

    [Theory]
    [InlineData("2026-01-15", "2026-01-14T23:00:00Z")]
    [InlineData("2026-07-01", "2026-06-30T22:00:00Z")]
    public void A_day_starts_at_midnight_in_the_company_time_zone(string day, string start)
    {
        var time = new CompanyTime(TimeProvider.System, Berlin);

        Assert.Equal(DateTimeOffset.Parse(start), time.StartOf(DateOnly.Parse(day)));
    }

    /// <summary>On these two days the clock changes in Berlin, so midnight to midnight is not 24 hours.</summary>
    [Theory]
    [InlineData("2026-03-29", 23)]
    [InlineData("2026-10-25", 25)]
    public void A_day_with_a_clock_change_is_shorter_or_longer(string day, int hours)
    {
        var time = new CompanyTime(TimeProvider.System, Berlin);
        var date = DateOnly.Parse(day);

        var length = time.StartOf(date.AddDays(1)) - time.StartOf(date);

        Assert.Equal(TimeSpan.FromHours(hours), length);
    }

    [Theory]
    [InlineData("2026-04-05", "2026-03-30")]
    [InlineData("2026-04-06", "2026-04-06")]
    [InlineData("2026-04-08", "2026-04-06")]
    [InlineData("2027-01-01", "2026-12-28")]
    public void A_week_starts_on_Monday(string day, string monday)
    {
        var time = new CompanyTime(TimeProvider.System, Berlin);

        Assert.Equal(DateOnly.Parse(monday), time.StartOfWeek(DateOnly.Parse(day)));
    }
}
