using System.Net;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class NoteTests(ApiFixture fixture)
{
    [Fact]
    public async Task A_manager_adds_a_note_and_the_version_stays()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.NotesUrl(order.Id), new { text = "  The customer is in after 14:00.  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        var note = Assert.Single(details.GetProperty("notes").EnumerateArray());
        Assert.Equal("The customer is in after 14:00.", note.GetProperty("text").GetString());
        Assert.Equal("Maria Keller", note.GetProperty("authorName").GetString());
        Assert.True(note.GetProperty("createdAt").GetDateTimeOffset() > Shop.Now);
        Assert.Equal(order.Version, details.GetProperty("version").GetInt32());

        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(order.Version, saved.Version);
        Assert.Equal(shop.Manager.Id, Assert.Single(saved.Notes).AuthorId);
        Assert.Equal(order.History.Count, saved.History.Count);
    }

    [Fact]
    public async Task A_technician_adds_a_note_to_an_own_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.NotesUrl(order.Id), new { text = "The pump is broken." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var note = Assert.Single((await response.ReadJsonAsync()).GetProperty("notes").EnumerateArray());
        Assert.Equal("Jonas Weber", note.GetProperty("authorName").GetString());
    }

    /// <summary>A note needs no version. Someone who read the order before the last change can still add one.</summary>
    [Fact]
    public async Task A_note_is_saved_after_someone_else_changed_the_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var manager = await shop.ManagerClientAsync();
        using var technician = await shop.TechnicianClientAsync();
        using var edit = await manager.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "A new title"));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        using var response = await technician.PostWithTokenAsync(
            Orders.NotesUrl(order.Id), new { text = "The pump is broken.", version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Single(saved.Notes);
        Assert.Equal("A new title", saved.Title);
        Assert.Equal(order.Version + 1, saved.Version);
    }

    public static TheoryData<string?> BrokenTexts => [(string?)null, "", "   ", new string('a', 2001)];

    [Theory]
    [MemberData(nameof(BrokenTexts))]
    public async Task A_text_outside_its_limit_returns_400_for_that_field(string? text)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.NotesUrl(order.Id), new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal("text", Assert.Single(errors.EnumerateObject()).Name);
        Assert.Empty((await fixture.SavedAsync(order.Id)).Notes);
    }

    [Theory]
    [InlineData(WorkOrderStatus.Closed)]
    [InlineData(WorkOrderStatus.Cancelled)]
    public async Task A_final_order_returns_409(WorkOrderStatus status)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(status);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.NotesUrl(order.Id), new { text = "Too late." });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.action_not_allowed", await response.ReadCodeAsync());
        Assert.Empty((await fixture.SavedAsync(order.Id)).Notes);
    }

    [Fact]
    public async Task An_unknown_order_returns_404()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.NotesUrl(Guid.CreateVersion7()), new { text = "Hello." });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }
}
