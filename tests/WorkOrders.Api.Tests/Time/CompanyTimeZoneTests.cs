namespace WorkOrders.Api.Tests.Time;

/// <summary>
/// .NET also takes Windows names for a time zone. PostgreSQL does not, and the report hands the name to it.
/// </summary>
public sealed class CompanyTimeZoneTests(ApiFixture fixture)
{
    [Theory]
    [InlineData("W. Europe Standard Time")]
    [InlineData("Europe/Nowhere")]
    public void The_app_does_not_start_with_a_time_zone_name_that_PostgreSQL_does_not_know(string name)
    {
        using var factory = fixture.CreateFactory(fixture.ConnectionString, settings: [("Company:TimeZone", name)]);

        var error = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("Company:TimeZone", error.Message);
        Assert.Contains(name, error.Message);
        Assert.Contains("Europe/Berlin", error.Message);
    }
}
