using WorkOrders.Domain.Tests.StatusRules;

namespace WorkOrders.Domain.Tests;

public sealed class WorkOrderNotesTests
{
    [Fact]
    public void A_note_keeps_its_author_and_time_and_leaves_the_version_alone()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.AddNote("The customer is home after 4 pm", scenario.Technician, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var note = Assert.Single(order.Notes);
        Assert.Equal("The customer is home after 4 pm", note.Text);
        Assert.Equal(scenario.Technician.Id, note.AuthorId);
        Assert.Equal(Scenario.Later, note.CreatedAt);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Theory]
    [MemberData(nameof(AllowedActionsTests.EveryStatusAndActor), MemberType = typeof(AllowedActionsTests))]
    public void Adding_a_note_follows_the_specification(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;

        var result = order.AddNote("Called the customer", scenario.User(actor), Scenario.Later);

        if (Expected.Allows(status, actor, WorkOrderAction.AddNote))
        {
            Assert.True(result.IsSuccess, result.Error?.Code);
            Assert.Single(order.Notes);
        }
        else
        {
            Assert.Equal(Expected.Refusal(actor, WorkOrderAction.AddNote), result.Error);
            Assert.Empty(order.Notes);
        }
    }
}
