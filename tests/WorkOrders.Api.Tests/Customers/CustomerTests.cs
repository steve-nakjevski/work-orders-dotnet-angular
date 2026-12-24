using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Customers;

/// <summary>Create, read, edit and archive one customer, as a manager.</summary>
public sealed class CustomerTests(ApiFixture fixture)
{
    private const string Url = "/api/customers";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static TheoryData<string, string?, string?, string?, string?> BrokenLimits => new()
    {
        { "name", null, "030 5550 142", null, null },
        { "name", "   ", "030 5550 142", null, null },
        { "name", "A", "030 5550 142", null, null },
        { "name", new string('a', Limits.CustomerNameMax + 1), "030 5550 142", null, null },
        { "phone", "Cafe Lindenhof", null, null, null },
        { "phone", "Cafe Lindenhof", "1234", null, null },
        { "phone", "Cafe Lindenhof", new string('1', Limits.CustomerPhoneMax + 1), null, null },
        { "email", "Cafe Lindenhof", "030 5550 142", "office.example.com", null },
        { "email", "Cafe Lindenhof", "030 5550 142", new string('a', Limits.CustomerEmailMax) + "@example.com", null },
        { "address", "Cafe Lindenhof", "030 5550 142", null, new string('a', Limits.CustomerAddressMax + 1) },
    };

    [Fact]
    public async Task Create_returns_201_with_the_customer_and_its_address()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Url, new
        {
            name = "Cafe Lindenhof",
            phone = "030 5550 142",
            email = "office@lindenhof.example.com",
            address = "Lindenweg 4, Berlin",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadJsonAsync();
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal($"{Url}/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("Cafe Lindenhof", created.GetProperty("name").GetString());
        Assert.Equal("030 5550 142", created.GetProperty("phone").GetString());
        Assert.Equal("office@lindenhof.example.com", created.GetProperty("email").GetString());
        Assert.Equal("Lindenweg 4, Berlin", created.GetProperty("address").GetString());
        Assert.False(created.GetProperty("isArchived").GetBoolean());

        var read = await client.GetJsonAsync($"{Url}/{id}");
        Assert.Equal(created.GetRawText(), read.GetRawText());
    }

    [Fact]
    public async Task Create_stores_the_text_without_the_spaces_around_it_and_empty_fields_as_nothing()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Url, new
        {
            name = "  Cafe Lindenhof ",
            phone = " 030 5550 142 ",
            email = "  ",
            address = "",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadJsonAsync();
        Assert.Equal("Cafe Lindenhof", created.GetProperty("name").GetString());
        Assert.Equal("030 5550 142", created.GetProperty("phone").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("email").ValueKind);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("address").ValueKind);
    }

    [Theory]
    [MemberData(nameof(BrokenLimits))]
    public async Task Create_returns_400_and_names_the_field(
        string field, string? name, string? phone, string? email, string? address)
    {
        using var client = await ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Url, new { name, phone, email, address });

        await AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task Create_accepts_the_longest_allowed_values()
    {
        using var client = await ManagerClientAsync();
        const string domain = "@example.com";

        using var response = await client.PostWithTokenAsync(Url, new
        {
            name = new string('a', Limits.CustomerNameMax),
            phone = new string('1', Limits.CustomerPhoneMax),
            email = new string('a', 64) + "@" + new string('b', Limits.CustomerEmailMax - 64 - domain.Length - 1) + ".example.com",
            address = new string('a', Limits.CustomerAddressMax),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_returns_400_without_field_errors_when_the_body_is_not_json()
    {
        using var client = await ManagerClientAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = new StringContent("{ name:", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(AuthClient.TokenHeader, await client.GetAntiforgeryTokenAsync());

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Get_returns_404_for_an_unknown_id()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.GetAsync($"{Url}/{Guid.CreateVersion7()}", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Get_returns_404_for_an_id_that_is_not_an_id()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.GetAsync($"{Url}/abc", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Update_replaces_the_data_and_returns_the_customer()
    {
        var customer = await SavedCustomerAsync();
        using var client = await ManagerClientAsync();

        using var response = await client.PutWithTokenAsync($"{Url}/{customer.Id}", new
        {
            name = " Hotel Seeblick ",
            phone = "040 5550 177",
            email = (string?)null,
            address = "Uferweg 12, Hamburg",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadJsonAsync();
        Assert.Equal(customer.Id, updated.GetProperty("id").GetGuid());
        Assert.Equal("Hotel Seeblick", updated.GetProperty("name").GetString());
        Assert.Equal("040 5550 177", updated.GetProperty("phone").GetString());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("email").ValueKind);
        Assert.Equal("Uferweg 12, Hamburg", updated.GetProperty("address").GetString());

        var read = await client.GetJsonAsync($"{Url}/{customer.Id}");
        Assert.Equal(updated.GetRawText(), read.GetRawText());
    }

    [Theory]
    [MemberData(nameof(BrokenLimits))]
    public async Task Update_returns_400_and_names_the_field(
        string field, string? name, string? phone, string? email, string? address)
    {
        var customer = await SavedCustomerAsync();
        using var client = await ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            $"{Url}/{customer.Id}", new { name, phone, email, address });

        await AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task Update_returns_404_for_an_unknown_id()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            $"{Url}/{Guid.CreateVersion7()}", new { name = "Hotel Seeblick", phone = "040 5550 177" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    /// <summary>The fields are checked before the database is read.</summary>
    [Fact]
    public async Task Update_returns_400_before_404()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            $"{Url}/{Guid.CreateVersion7()}", new { name = "A", phone = "040 5550 177" });

        await AssertFieldErrorAsync(response, "name");
    }

    [Fact]
    public async Task Archive_returns_the_archived_customer()
    {
        var customer = await SavedCustomerAsync();
        using var client = await ManagerClientAsync();

        using var response = await client.PostWithTokenAsync($"{Url}/{customer.Id}/archive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("isArchived").GetBoolean());
        var read = await client.GetJsonAsync($"{Url}/{customer.Id}");
        Assert.True(read.GetProperty("isArchived").GetBoolean());
    }

    [Fact]
    public async Task Archive_twice_succeeds()
    {
        var customer = await SavedCustomerAsync();
        using var client = await ManagerClientAsync();
        using var first = await client.PostWithTokenAsync($"{Url}/{customer.Id}/archive");

        using var second = await client.PostWithTokenAsync($"{Url}/{customer.Id}/archive");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True((await second.ReadJsonAsync()).GetProperty("isArchived").GetBoolean());
    }

    [Fact]
    public async Task Archive_returns_404_for_an_unknown_id()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.PostWithTokenAsync($"{Url}/{Guid.CreateVersion7()}/archive");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    internal static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync();
        Assert.Equal("request.invalid", problem.GetProperty("code").GetString());
        var errors = problem.GetProperty("errors").EnumerateObject().Select(error => error.Name);
        Assert.Equal([field], errors);
    }

    private async Task<HttpClient> ManagerClientAsync() =>
        await fixture.CreateClientAsync(await TestLogin.CreateAsync(fixture, Role.Manager));

    private async Task<Customer> SavedCustomerAsync()
    {
        var customer = new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await fixture.SaveAsync(customer);
        return customer;
    }
}
