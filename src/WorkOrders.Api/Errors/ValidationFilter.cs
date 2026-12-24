using WorkOrders.Application.Validation;

namespace WorkOrders.Api.Errors;

/// <summary>
/// Answers 400 with the errors by field before the endpoint runs. It sits on the whole /api group,
/// after the login, role and antiforgery checks and before any handler reads the database.
/// </summary>
internal sealed class ValidationFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var argument in context.Arguments)
        {
            if (argument is IValidatedRequest request && request.Validate() is { Count: > 0 } errors)
            {
                return Problems.Validation(errors);
            }
        }

        return await next(context);
    }
}
