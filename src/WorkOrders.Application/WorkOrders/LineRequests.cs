using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed record AddLineRequest(
    LineKind? Kind, string? Description, decimal? Quantity, decimal? UnitPrice, int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules()
            .Required("kind", Kind)
            .Defined("kind", Kind)
            .Line(Description, Quantity, UnitPrice)
            .Required("version", Version)
            .Errors;
}

/// <summary>The kind of a line stays as it was added.</summary>
public sealed record UpdateLineRequest(
    string? Description, decimal? Quantity, decimal? UnitPrice, int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules().Line(Description, Quantity, UnitPrice).Required("version", Version).Errors;
}

/// <summary>A DELETE has no body, so the version comes in the query string.</summary>
public sealed record RemoveLineRequest(int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() => new Rules().Required("version", Version).Errors;
}

internal static class LineRules
{
    /// <summary>A quantity is more than 0. A price may be 0, for a part that costs nothing.</summary>
    public static Rules Line(this Rules rules, string? description, decimal? quantity, decimal? unitPrice) =>
        rules
            .Required("description", description, Limits.LineDescriptionMin, Limits.LineDescriptionMax)
            .Number("quantity", quantity, 0, Limits.QuantityMax, aboveMin: true)
            .Number("unitPrice", unitPrice, 0, Limits.UnitPriceMax);
}
