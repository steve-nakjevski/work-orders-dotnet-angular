namespace WorkOrders.Domain.Tests;

public sealed class CustomerTests
{
    [Fact]
    public void A_new_customer_is_not_archived()
    {
        var customer = Some.Customer();

        Assert.False(customer.IsArchived);
    }

    [Fact]
    public void Archive_marks_the_customer_as_archived()
    {
        var customer = Some.Customer();

        customer.Archive();

        Assert.True(customer.IsArchived);
    }

    [Fact]
    public void Archive_twice_keeps_the_customer_archived()
    {
        var customer = Some.Customer();

        customer.Archive();
        customer.Archive();

        Assert.True(customer.IsArchived);
    }
}
