namespace WorkOrders.Domain.Tests;

public sealed class WorkOrderNumberTests
{
    [Theory]
    [InlineData(1, "WO-000001")]
    [InlineData(123, "WO-000123")]
    [InlineData(999999, "WO-999999")]
    [InlineData(1234567, "WO-1234567")]
    public void The_number_is_shown_with_at_least_six_digits(int number, string text)
    {
        Assert.Equal(text, WorkOrderNumber.Format(number));
    }
}
