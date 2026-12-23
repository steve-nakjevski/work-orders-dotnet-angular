using System.Globalization;

namespace WorkOrders.Domain.Tests;

public sealed class WorkOrderLineTests
{
    [Theory]
    [InlineData("3", "19.99", "59.97")]
    [InlineData("1.5", "40", "60.00")]
    [InlineData("0.5", "0.05", "0.03")] // 0.025 goes up, bankers' rounding would give 0.02
    [InlineData("0.5", "0.01", "0.01")] // 0.005 goes up, bankers' rounding would give 0.00
    [InlineData("0.25", "0.10", "0.03")] // 0.025
    [InlineData("0.33", "0.33", "0.11")] // 0.1089 goes down
    [InlineData("2", "0", "0")]
    public void Total_is_quantity_times_unit_price_rounded_half_away_from_zero(
        string quantity, string unitPrice, string expected)
    {
        var line = new WorkOrderLine(LineKind.Part, "Door seal", Parse(quantity), Parse(unitPrice));

        Assert.Equal(Parse(expected), line.Total);
    }

    private static decimal Parse(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
