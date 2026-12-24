using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Persistence;

public sealed class WorkOrderMappingTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_migrations_match_the_model()
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Saves_and_loads_an_order_with_its_lines_notes_and_history()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.OrderInProgress();
        Assert.True(order.AddLine(LineKind.Labour, "Repair", 1.25m, 68.00m, data.Technician).IsSuccess);
        Assert.True(order.AddLine(LineKind.Part, "Refrigerant refill", 0.75m, 95.99m, data.Technician).IsSuccess);
        Assert.True(order.AddNote("The customer is in after 14:00.", data.Manager, SavedData.Now).IsSuccess);
        Assert.True(order.ChangeStatus(StatusAction.Complete, null, data.Technician, SavedData.Now).IsSuccess);
        await SaveNewAsync(order);

        var loaded = await LoadAsync(order.Id);

        Assert.Equal(data.Customer.Id, loaded.CustomerId);
        Assert.Equal("Coffee machine shows error 8", loaded.Title);
        Assert.Equal("It stops after the first cup.", loaded.Description);
        Assert.Equal("Coffee machine", loaded.Appliance);
        Assert.Equal(Priority.High, loaded.Priority);
        Assert.Equal(WorkOrderStatus.Completed, loaded.Status);
        Assert.Equal(data.Technician.Id, loaded.AssignedTechnicianId);
        Assert.Equal(new DateOnly(2026, 3, 20), loaded.DueDate);
        Assert.Equal(SavedData.Now, loaded.CreatedAt);
        Assert.Equal(data.Manager.Id, loaded.CreatedBy);
        Assert.Equal(SavedData.Now, loaded.CompletedAt);
        Assert.Equal(order.Version, loaded.Version);

        Assert.Equal(85.00m, loaded.LabourTotal);
        Assert.Equal(71.99m, loaded.PartsTotal);
        var note = Assert.Single(loaded.Notes);
        Assert.Equal("The customer is in after 14:00.", note.Text);
        Assert.Equal(data.Manager.Id, note.AuthorId);

        // All rows of this order have the same time, so only the set is compared, not the order.
        Assert.Equal(
            new[] { HistoryAction.Create, HistoryAction.Assign, HistoryAction.Start, HistoryAction.Complete }.Order(),
            loaded.History.Select(entry => entry.Action).Order());
        var assigned = loaded.History.Single(entry => entry.Action == HistoryAction.Assign);
        Assert.Equal(WorkOrderStatus.New, assigned.FromStatus);
        Assert.Equal(WorkOrderStatus.Assigned, assigned.ToStatus);
        Assert.Null(assigned.FromTechnicianId);
        Assert.Equal(data.Technician.Id, assigned.ToTechnicianId);
    }

    [Fact]
    public async Task Takes_the_order_number_from_the_database_sequence()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var first = data.NewOrder();
        var second = data.NewOrder();

        await SaveNewAsync(first);
        await SaveNewAsync(second);

        Assert.True(first.Number > 0);
        Assert.True(second.Number > first.Number);
    }

    // The entities create their own ids. If EF Core thought it had to create them,
    // it would take a new row with an id for an existing one, and send an UPDATE that finds nothing.
    [Fact]
    public async Task Saves_a_line_a_note_and_a_history_row_added_to_a_loaded_order()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.OrderInProgress();
        await SaveNewAsync(order);

        await using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var loaded = await WithEverything(db.WorkOrders).SingleAsync(o => o.Id == order.Id, Cancellation);

            Assert.True(loaded.AddLine(LineKind.Labour, "Diagnosis", 0.5m, 68.00m, data.Technician).IsSuccess);
            Assert.True(loaded.AddNote("The pump is ordered.", data.Technician, SavedData.Now).IsSuccess);
            Assert.True(loaded.ChangeStatus(
                StatusAction.WaitForParts, "Waiting for the pump.", data.Technician, SavedData.Now).IsSuccess);
            await db.SaveChangesAsync(Cancellation);
        }

        var saved = await LoadAsync(order.Id);
        Assert.Single(saved.Lines);
        Assert.Single(saved.Notes);
        Assert.Equal(4, saved.History.Count);
        Assert.Equal(WorkOrderStatus.WaitingForParts, saved.Status);
    }

    [Fact]
    public async Task Saves_an_edited_line_and_deletes_a_removed_one()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.OrderInProgress();
        Assert.True(order.AddLine(LineKind.Labour, "Repair", 1m, 68.00m, data.Technician).IsSuccess);
        Assert.True(order.AddLine(LineKind.Part, "Drain pump", 1m, 38.50m, data.Technician).IsSuccess);
        await SaveNewAsync(order);

        await using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var loaded = await WithEverything(db.WorkOrders).SingleAsync(o => o.Id == order.Id, Cancellation);
            var labour = loaded.Lines.Single(line => line.Kind == LineKind.Labour);
            var part = loaded.Lines.Single(line => line.Kind == LineKind.Part);

            Assert.True(loaded.EditLine(labour.Id, "Repair", 2m, 68.00m, data.Technician).IsSuccess);
            Assert.True(loaded.RemoveLine(part.Id, data.Technician).IsSuccess);
            await db.SaveChangesAsync(Cancellation);
        }

        var saved = await LoadAsync(order.Id);
        var line = Assert.Single(saved.Lines);
        Assert.Equal(136.00m, line.Total);
    }

    [Fact]
    public async Task Refuses_to_save_over_a_change_someone_else_saved_first()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.NewOrder();
        await SaveNewAsync(order);

        await using var firstScope = fixture.CreateScope();
        await using var secondScope = fixture.CreateScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = await firstDb.WorkOrders.SingleAsync(o => o.Id == order.Id, Cancellation);
        var second = await secondDb.WorkOrders.SingleAsync(o => o.Id == order.Id, Cancellation);

        Assert.True(first.EditDetails("First title", null, "Printer", Priority.Low, null, data.Manager).IsSuccess);
        Assert.True(second.EditDetails("Second title", null, "Fridge", Priority.Urgent, null, data.Manager).IsSuccess);
        await firstDb.SaveChangesAsync(Cancellation);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync(Cancellation));
        Assert.Equal("First title", (await LoadAsync(order.Id)).Title);
    }

    [Fact]
    public async Task A_note_is_saved_even_when_someone_else_changed_the_order_meanwhile()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.NewOrder();
        await SaveNewAsync(order);

        await using var editScope = fixture.CreateScope();
        await using var noteScope = fixture.CreateScope();
        var editDb = editScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var noteDb = noteScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var edited = await editDb.WorkOrders.SingleAsync(o => o.Id == order.Id, Cancellation);
        var noted = await noteDb.WorkOrders.SingleAsync(o => o.Id == order.Id, Cancellation);

        Assert.True(edited.EditDetails("New title", null, "Printer", Priority.Low, null, data.Manager).IsSuccess);
        await editDb.SaveChangesAsync(Cancellation);
        Assert.True(noted.AddNote("Called the customer.", data.Manager, SavedData.Now).IsSuccess);
        await noteDb.SaveChangesAsync(Cancellation);

        var saved = await LoadAsync(order.Id);
        Assert.Equal("New title", saved.Title);
        Assert.Single(saved.Notes);
    }

    [Theory]
    [InlineData(0, 10, "ck_work_order_lines_quantity")]
    [InlineData(-1, 10, "ck_work_order_lines_quantity")]
    [InlineData(1, -0.01, "ck_work_order_lines_unit_price")]
    public async Task The_database_refuses_a_line_outside_the_limits(
        decimal quantity, decimal unitPrice, string constraint)
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.OrderInProgress();
        Assert.True(order.AddLine(LineKind.Part, "Door seal", quantity, unitPrice, data.Technician).IsSuccess);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => SaveNewAsync(order));

        var cause = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, cause.SqlState);
        Assert.Equal(constraint, cause.ConstraintName);
    }

    [Fact]
    public async Task The_database_refuses_a_title_above_the_limit()
    {
        var data = await SavedData.CreateAsync(fixture, Cancellation);
        var order = data.NewOrder(title: new string('x', Limits.TitleMax + 1));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => SaveNewAsync(order));

        var cause = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, cause.SqlState);
    }

    private static IQueryable<WorkOrder> WithEverything(IQueryable<WorkOrder> orders) =>
        orders.Include(order => order.Lines).Include(order => order.Notes).Include(order => order.History);

    private async Task SaveNewAsync(WorkOrder order)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(Cancellation);
    }

    private async Task<WorkOrder> LoadAsync(Guid id)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await WithEverything(db.WorkOrders).AsNoTracking().SingleAsync(order => order.Id == id, Cancellation);
    }
}
