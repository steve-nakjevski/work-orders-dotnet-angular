using Microsoft.AspNetCore.Http.HttpResults;
using WorkOrders.Domain;

namespace WorkOrders.Api.Errors;

/// <summary>Problem details answers. Each one has a stable "code" that the Angular app can rely on.</summary>
internal static class Problems
{
    public const string CodeKey = "code";

    public const string AntiforgeryInvalid = "antiforgery.invalid";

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

    public static ProblemHttpResult FromError(int status, Error error) =>
        TypedResults.Problem(
            detail: error.Message,
            statusCode: status,
            extensions: new Dictionary<string, object?> { [CodeKey] = error.Code });

    /// <summary>400 with the messages for each field, so the form can show them next to it.</summary>
    public static ValidationProblem Validation(IDictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(
            errors,
            extensions: new Dictionary<string, object?> { [CodeKey] = DefaultCode(StatusCodes.Status400BadRequest) });
}
