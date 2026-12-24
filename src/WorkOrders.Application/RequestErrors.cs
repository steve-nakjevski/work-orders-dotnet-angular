using WorkOrders.Domain;

namespace WorkOrders.Application;

public static class RequestErrors
{
    /// <summary>Also the answer for something the user may not see, so it can't be told apart from something missing.</summary>
    public static readonly Error NotFound =
        new("request.not_found", "Nothing is at this address.");
}
