using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using WorkOrders.Api.Errors;
using WorkOrders.Application.Auth;

namespace WorkOrders.Api.Auth;

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");

        auth.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            AntiforgeryCheck.IssueToken(context, antiforgery);
            return TypedResults.NoContent();
        }).AllowAnonymous();

        auth.MapPost("/login", async (
            LoginRequest request, LoginHandler handler, HttpContext context, CancellationToken cancellationToken) =>
        {
            var errors = request.Validate();
            if (errors.Count > 0)
            {
                return Problems.Validation(errors);
            }

            var result = await handler.HandleAsync(request, cancellationToken);
            if (!result.IsSuccess)
            {
                return Problems.FromError(StatusCodes.Status401Unauthorized, result.Error);
            }

            await context.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme, result.Value.ToPrincipal());
            return Results.Ok(result.Value);
        }).AllowAnonymous().RequireRateLimiting(LoginRateLimit.Policy);

        auth.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.NoContent();
        });

        auth.MapGet("/me", async (GetCurrentUserHandler handler, CancellationToken cancellationToken) =>
            await handler.HandleAsync(cancellationToken) is { } user
                ? Results.Ok(user)
                : Results.Unauthorized());
    }
}
