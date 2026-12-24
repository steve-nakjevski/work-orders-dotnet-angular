using Microsoft.AspNetCore.Antiforgery;
using WorkOrders.Api.Errors;

namespace WorkOrders.Api.Auth;

internal static class AntiforgeryCheck
{
    public const string HeaderName = "X-XSRF-TOKEN";
    public const string TokenCookieName = "XSRF-TOKEN";

    /// <summary>
    /// Refuses every request that changes something and has no valid token.
    /// The built-in middleware checks only endpoints that read a form, and this API reads JSON.
    /// </summary>
    public static IApplicationBuilder UseAntiforgeryCheck(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var changesSomething = !(HttpMethods.IsGet(context.Request.Method)
                || HttpMethods.IsHead(context.Request.Method)
                || HttpMethods.IsOptions(context.Request.Method)
                || HttpMethods.IsTrace(context.Request.Method));

            if (changesSomething)
            {
                try
                {
                    await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
                }
                catch (AntiforgeryValidationException)
                {
                    await Problems
                        .FromError(StatusCodes.Status400BadRequest, new(
                            Problems.AntiforgeryInvalid,
                            "The antiforgery token is missing or not valid. Reload the page and try again."))
                        .ExecuteAsync(context);
                    return;
                }
            }

            await next(context);
        });

    /// <summary>
    /// Puts the token in a cookie that scripts can read. The Angular app sends it back in a header,
    /// which a page from another site can't do.
    /// </summary>
    public static void IssueToken(HttpContext context, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        context.Response.Cookies.Append(TokenCookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Strict,
            Secure = context.Request.IsHttps,
            Path = "/",
        });
    }
}
