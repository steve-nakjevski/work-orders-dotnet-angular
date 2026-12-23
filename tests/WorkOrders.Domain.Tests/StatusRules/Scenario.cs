namespace WorkOrders.Domain.Tests.StatusRules;

public enum Actor
{
    Manager,
    AssignedTechnician,
    OtherTechnician,
}

/// <summary>One order brought to a status through the public methods, with the people around it.</summary>
internal sealed class Scenario
{
    public static readonly DateTimeOffset Later = Some.Now.AddHours(2);

    private Scenario() => Order = Some.Order(Manager);

    public User Manager { get; } = Some.Manager();

    /// <summary>Assigned to the order in every status except New.</summary>
    public User Technician { get; } = Some.Technician();

    public User OtherTechnician { get; } = Some.Technician();

    public WorkOrder Order { get; }

    public static Scenario In(WorkOrderStatus status)
    {
        var scenario = new Scenario();
        scenario.MoveTo(status);
        return scenario;
    }

    /// <summary>Takes a New order to the status.</summary>
    public void MoveTo(WorkOrderStatus status)
    {
        switch (status)
        {
            case WorkOrderStatus.New:
                break;
            case WorkOrderStatus.Assigned:
                Assign();
                break;
            case WorkOrderStatus.InProgress:
                Assign();
                Do(WorkOrderAction.Start);
                break;
            case WorkOrderStatus.WaitingForParts:
                Assign();
                Do(WorkOrderAction.Start);
                Do(WorkOrderAction.WaitForParts, "The pump is ordered");
                break;
            case WorkOrderStatus.Completed:
                Complete();
                break;
            case WorkOrderStatus.Closed:
                Complete();
                Do(WorkOrderAction.Close);
                break;
            case WorkOrderStatus.Cancelled:
                Do(WorkOrderAction.Cancel, "The customer bought a new machine");
                break;
        }

        Assert.Equal(status, Order.Status);
    }

    public User User(Actor actor) => actor switch
    {
        Actor.Manager => Manager,
        Actor.AssignedTechnician => Technician,
        _ => OtherTechnician,
    };

    public void AddLabour() =>
        Must(Order.AddLine(LineKind.Labour, "Replaced the pump", 1.5m, 48m, Manager));

    public void AddPart() =>
        Must(Order.AddLine(LineKind.Part, "Drain pump", 1m, 39.90m, Manager));

    private void Assign() => Must(Order.Assign(Technician, Manager, Some.Now));

    private void Do(WorkOrderAction action, string? comment = null) =>
        Must(Order.ChangeStatus(action, comment, Manager, Some.Now));

    private void Complete()
    {
        Assign();
        Do(WorkOrderAction.Start);
        AddLabour();
        Do(WorkOrderAction.Complete);
    }

    private static void Must(Result result) => Assert.True(result.IsSuccess, result.Error?.Code);
}
