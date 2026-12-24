namespace WorkOrders.Domain;

public sealed class WorkOrderLine(LineKind kind, string description, decimal quantity, decimal unitPrice)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public LineKind Kind { get; private set; } = kind;

    public string Description { get; private set; } = description;

    public decimal Quantity { get; private set; } = quantity;

    public decimal UnitPrice { get; private set; } = unitPrice;

    /// <summary>The kind is not here on purpose: a line never changes its kind.</summary>
    internal void Update(string description, decimal quantity, decimal unitPrice)
    {
        Description = description;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public decimal Total => Math.Round(Quantity * UnitPrice, Limits.DecimalPlaces, MidpointRounding.AwayFromZero);
}
