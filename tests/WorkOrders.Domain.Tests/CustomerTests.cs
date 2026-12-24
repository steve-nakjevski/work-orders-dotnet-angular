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

    [Fact]
    public void Update_replaces_the_contact_data()
    {
        var customer = Some.Customer();

        customer.Update("Hotel Seeblick", "040 5550 177", null, "Uferweg 12, Hamburg");

        Assert.Equal("Hotel Seeblick", customer.Name);
        Assert.Equal("040 5550 177", customer.Phone);
        Assert.Null(customer.Email);
        Assert.Equal("Uferweg 12, Hamburg", customer.Address);
    }

    [Fact]
    public void Update_keeps_the_id_and_the_archive_mark()
    {
        var customer = Some.Customer();
        var id = customer.Id;
        customer.Archive();

        customer.Update("Hotel Seeblick", "040 5550 177", null, null);

        Assert.Equal(id, customer.Id);
        Assert.True(customer.IsArchived);
    }
}
