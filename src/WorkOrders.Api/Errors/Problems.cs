using Microsoft.AspNetCore.Http.HttpResults;
using WorkOrders.Application;
using WorkOrders.Application.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Errors;

/// <summary>Problem details answers. Each one has a stable "code" that the Angular app can rely on.</summary>
internal static class Problems
{
    public const string CodeKey = "code";

    public static readonly Error AntiforgeryInvalid = new(
        "antiforgery.invalid", "The antiforgery token is missing or not valid. Reload the page and try again.");

    /// <summary>The code for answers that come from the framework, such as a 401 for a missing cookie.</summary>
    public static string? DefaultCode(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => "request.invalid",
        StatusCodes.Status401Unauthorized => "auth.not_logged_in",
        StatusCodes.Status403Forbidden => "auth.forbidden",
        StatusCodes.Status404NotFound => "request.not_found",
        StatusCodes.Status429TooManyRequests => "auth.too_many_attempts",
        StatusCodes.Status500InternalServerError => "server.error",
        _ => null,
    };

    public static IResult FromError(Error error) =>
        RequestErrors.FieldOf(error) is { } field
            ? Validation(new Dictionary<string, string[]> { [field] = [error.Message] })
            : TypedResults.Problem(
                detail: error.Message,
                statusCode: StatusOf(error),
                extensions: new Dictionary<string, object?> { [CodeKey] = error.Code });

    /// <summary>
    /// The one place that turns an error into a status, so no endpoint picks its own.
    /// Everything not named here is a rule the request broke, which is a 409.
    /// </summary>
    private static int StatusOf(Error error)
    {
        if (error == AntiforgeryInvalid || error == RequestErrors.ExportTooLarge)
        {
            return StatusCodes.Status400BadRequest;
        }

        if (error == AuthErrors.InvalidCredentials)
        {
            return StatusCodes.Status401Unauthorized;
        }

        if (error == WorkOrderErrors.RoleNotAllowed)
        {
            return StatusCodes.Status403Forbidden;
        }

        if (error == RequestErrors.NotFound || error == WorkOrderErrors.LineNotFound)
        {
            return StatusCodes.Status404NotFound;
        }

        return StatusCodes.Status409Conflict;
    }

    /// <summary>400 with the messages for each field, so the form can show them next to it.</summary>
    public static ValidationProblem Validation(IDictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(
            errors,
            extensions: new Dictionary<string, object?> { [CodeKey] = DefaultCode(StatusCodes.Status400BadRequest) });
}
