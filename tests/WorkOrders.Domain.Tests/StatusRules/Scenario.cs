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
                Do(StatusAction.Start);
                break;
            case WorkOrderStatus.WaitingForParts:
                Assign();
                Do(StatusAction.Start);
                Do(StatusAction.WaitForParts, "The pump is ordered");
                break;
            case WorkOrderStatus.Completed:
                Complete();
                break;
            case WorkOrderStatus.Closed:
                Complete();
                Do(StatusAction.Close);
                break;
            case WorkOrderStatus.Cancelled:
                Do(StatusAction.Cancel, "The customer bought a new machine");
                break;
        }

        Assert.Equal(status, Order.Status);
    }

    /// <summary>
    /// An order with one labour line and one part line, in that order. Lines can be added only
    /// from In progress on, so there is no such order in New or Assigned.
    /// </summary>
    public static Scenario WithLines(WorkOrderStatus status)
    {
        var scenario = new Scenario();
        scenario.Assign();
        scenario.Do(StatusAction.Start);
        scenario.AddLabour();
        scenario.AddPart();
        switch (status)
        {
            case WorkOrderStatus.InProgress:
                break;
            case WorkOrderStatus.WaitingForParts:
                scenario.Do(StatusAction.WaitForParts, "The pump is ordered");
                break;
            case WorkOrderStatus.Completed:
                scenario.Do(StatusAction.Complete);
                break;
            case WorkOrderStatus.Closed:
                scenario.Do(StatusAction.Complete);
                scenario.Do(StatusAction.Close);
                break;
            case WorkOrderStatus.Cancelled:
                scenario.Do(StatusAction.Cancel, "The customer bought a new machine");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "This status can't have lines.");
        }

        Assert.Equal(status, scenario.Order.Status);
        return scenario;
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

    private void Do(StatusAction action, string? comment = null) =>
        Must(Order.ChangeStatus(action, comment, Manager, Some.Now));

    private void Complete()
    {
        Assign();
        Do(StatusAction.Start);
        AddLabour();
        Do(StatusAction.Complete);
    }

    private static void Must(Result result) => Assert.True(result.IsSuccess, result.Error?.Code);
}
