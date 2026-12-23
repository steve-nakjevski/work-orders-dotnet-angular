namespace WorkOrders.Domain;

public sealed record AllowedAction(WorkOrderAction Action, bool CommentRequired);
