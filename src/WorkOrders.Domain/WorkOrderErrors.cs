namespace WorkOrders.Domain;

public static class WorkOrderErrors
{
    public static readonly Error RoleNotAllowed =
        new("work_order.role_not_allowed", "Your role can't do this.");

    public static readonly Error ActionNotAllowed =
        new("work_order.action_not_allowed", "This action isn't possible for this order right now.");

    public static readonly Error CommentRequired =
        new("work_order.comment_required", "A comment is required.");

    public static readonly Error LabourRequired =
        new("work_order.labour_required", "The order needs at least one labour line.");

    public static readonly Error TechnicianNotAvailable =
        new("work_order.technician_not_available", "The order can be assigned only to an active technician.");

    public static readonly Error CustomerArchived =
        new("work_order.customer_archived", "An archived customer can't get new orders.");

    public static readonly Error CustomerLocked =
        new("work_order.customer_locked", "The customer can be changed only while the order is New.");

    public static readonly Error StaleVersion =
        new("work_order.stale_version", "Someone else changed this order. Reload it and try again.");

    public static readonly Error LineNotFound =
        new("work_order.line_not_found", "The line doesn't exist on this order.");
}
