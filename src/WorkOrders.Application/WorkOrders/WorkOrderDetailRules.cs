using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

internal static class WorkOrderDetailRules
{
    /// <summary>The fields a new order and an edit have in common.</summary>
    public static Rules Details(
        this Rules rules,
        Guid? customerId,
        string? title,
        string? description,
        string? appliance,
        Priority? priority,
        DateOnly? dueDate) =>
        rules
            .Required("customerId", customerId)
            .Required("title", title, Limits.TitleMin, Limits.TitleMax)
            .Optional("description", description, Limits.TextMax)
            .Required("appliance", appliance, Limits.ApplianceMin, Limits.ApplianceMax)
            .Required("priority", priority)
            .Defined("priority", priority)
            .Day("dueDate", dueDate);
}
