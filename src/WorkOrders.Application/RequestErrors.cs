using WorkOrders.Domain;

namespace WorkOrders.Application;

public static class RequestErrors
{
    /// <summary>Also the answer for something the user may not see, so it can't be told apart from something missing.</summary>
    public static readonly Error NotFound =
        new("request.not_found", "Nothing is at this address.");

    /// <summary>
    /// An id in a request body that points at nothing. The validation filter can't see this, because it
    /// doesn't read the database, so the handler answers with one of these and the API turns it into
    /// the same 400 for that field.
    /// </summary>
    public static readonly Error UnknownCustomer =
        new("request.invalid", "This customer doesn't exist.");

    public static readonly Error UnknownTechnician =
        new("request.invalid", "This user doesn't exist.");

    /// <summary>The field of the request that the error is about, if it is about one.</summary>
    public static string? FieldOf(Error error)
    {
        if (error == UnknownCustomer)
        {
            return "customerId";
        }

        return error == UnknownTechnician ? "technicianId" : null;
    }
}
