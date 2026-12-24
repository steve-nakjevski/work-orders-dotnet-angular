namespace WorkOrders.Domain;

public enum Role
{
    Manager,
    Technician,
}

public enum Priority
{
    Low,
    Normal,
    High,
    Urgent,
}

public enum LineKind
{
    Labour,
    Part,
}

public enum WorkOrderStatus
{
    New,
    Assigned,
    InProgress,
    WaitingForParts,
    Completed,
    Closed,
    Cancelled,
}

/// <summary>Everything a user can ask to do with an existing order.</summary>
public enum WorkOrderAction
{
    Edit,
    ChangeCustomer,
    Assign,
    Reassign,
    Unassign,
    Start,
    WaitForParts,
    Resume,
    Complete,
    Reopen,
    Close,
    Cancel,
    AddNote,
    EditLines,
}

/// <summary>The actions that only move an order to another status. These are what the status endpoint accepts.</summary>
public enum StatusAction
{
    Start,
    WaitForParts,
    Resume,
    Complete,
    Reopen,
    Close,
    Cancel,
}

/// <summary>The actions that write a history row.</summary>
public enum HistoryAction
{
    Create,
    Assign,
    Reassign,
    Unassign,
    Start,
    WaitForParts,
    Resume,
    Complete,
    Reopen,
    Close,
    Cancel,
}
