using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Customers;

public sealed class CustomerListTests(ApiFixture fixture)
{
    private const string Url = "/api/customers";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_finds_the_text_anywhere_in_the_name_in_any_case()
    {
        var token = TestDatabase.NewToken();
        await fixture.SaveAsync(NewCustomer($"Cafe {token} Mitte"), NewCustomer("Cafe Lindenhof"));
        using var client = await ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search={token.ToUpperInvariant()}");

        Assert.Equal([$"Cafe {token} Mitte"], Names(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
    }

    /// <summary>"%" and "_" stand for any text in a SQL pattern. In the search they are plain characters.</summary>
    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Search_takes_pattern_characters_as_plain_text(string character)
    {
        var token = TestDatabase.NewToken();
        await fixture.SaveAsync(NewCustomer($"{token}x"), NewCustomer($"{token}{character}"));
        using var client = await ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search={Uri.EscapeDataString(token + character)}");

        Assert.Equal([$"{token}{character}"], Names(page));
    }

    [Fact]
    public async Task The_list_is_sorted_by_name_and_cut_into_pages()
    {
        var token = TestDatabase.NewToken();
        await fixture.SaveAsync(
            NewCustomer($"C {token}"), NewCustomer($"A {token}"), NewCustomer($"B {token}"));
        using var client = await ManagerClientAsync();

        var first = await client.GetJsonAsync($"{Url}?search={token}&pageSize=2");
        var second = await client.GetJsonAsync($"{Url}?search={token}&pageSize=2&page=2");

        Assert.Equal([$"A {token}", $"B {token}"], Names(first));
        Assert.Equal(1, first.GetProperty("page").GetInt32());
        Assert.Equal(2, first.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, first.GetProperty("total").GetInt32());
        Assert.Equal([$"C {token}"], Names(second));
        Assert.Equal(2, second.GetProperty("page").GetInt32());
    }

    /// <summary>Customers with the same name keep one order, so none shows on two pages.</summary>
    [Fact]
    public async Task Customers_with_the_same_name_are_sorted_by_id()
    {
        var token = TestDatabase.NewToken();
        var customers = Enumerable.Range(0, 5).Select(_ => NewCustomer($"Same {token}")).ToArray();
        await fixture.SaveAsync([.. customers]);
        using var client = await ManagerClientAsync();

        var ids = new List<Guid>();
        for (var page = 1; page <= 5; page++)
        {
            var result = await client.GetJsonAsync($"{Url}?search={token}&pageSize=1&page={page}");
            ids.Add(result.GetProperty("items")[0].GetProperty("id").GetGuid());
        }

        Assert.Equal(customers.Select(customer => customer.Id).Order(), ids);
    }

    [Fact]
    public async Task The_page_size_is_25_when_none_is_given()
    {
        var token = TestDatabase.NewToken();
        await fixture.SaveAsync([.. Enumerable.Range(0, 26).Select(number => NewCustomer($"{token} {number:D2}"))]);
        using var client = await ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search={token}");

        Assert.Equal(25, page.GetProperty("items").GetArrayLength());
        Assert.Equal(25, page.GetProperty("pageSize").GetInt32());
        Assert.Equal(26, page.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Archived_customers_are_listed_only_when_asked_for()
    {
        var token = TestDatabase.NewToken();
        var archived = NewCustomer($"{token} archived");
        archived.Archive();
        await fixture.SaveAsync(archived, NewCustomer($"{token} current"));
        using var client = await ManagerClientAsync();

        var standard = await client.GetJsonAsync($"{Url}?search={token}");
        var all = await client.GetJsonAsync($"{Url}?search={token}&includeArchived=true");

        Assert.Equal([$"{token} current"], Names(standard));
        Assert.Equal([$"{token} archived", $"{token} current"], Names(all));
    }

    [Theory]
    [InlineData("page", "page=0")]
    [InlineData("page", "page=10001")]
    [InlineData("pageSize", "pageSize=0")]
    [InlineData("pageSize", "pageSize=101")]
    [InlineData("search", "search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Returns_400_and_names_the_field(string field, string query)
    {
        using var client = await ManagerClientAsync();

        using var response = await client.GetAsync($"{Url}?{query}", Cancellation);

        await CustomerTests.AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task Returns_400_when_the_page_is_not_a_number()
    {
        using var client = await ManagerClientAsync();

        using var response = await client.GetAsync($"{Url}?page=two", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task The_largest_page_size_is_100()
    {
        using var client = await ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?pageSize=100");

        Assert.Equal(100, page.GetProperty("pageSize").GetInt32());
    }

    private static Customer NewCustomer(string name) => new(name, "030 5550 142", null, null);

    private static IEnumerable<string?> Names(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString());

    private async Task<HttpClient> ManagerClientAsync() =>
        await fixture.CreateClientAsync(await TestLogin.CreateAsync(fixture, Role.Manager));
}
