namespace WorkOrders.Application.Validation;

/// <summary>
/// A request that checks its own shape. One endpoint filter calls this for every request,
/// so an endpoint can't forget it and a handler only sees requests that passed.
/// </summary>
public interface IValidatedRequest
{
    /// <summary>The problems by field name, as the JSON spells it. Empty when the request is fine.</summary>
    Dictionary<string, string[]> Validate();
}
