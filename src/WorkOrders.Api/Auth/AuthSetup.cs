using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using WorkOrders.Application;
using WorkOrders.Application.Auth;
using WorkOrders.Domain;
using WorkOrders.Infrastructure;

namespace WorkOrders.Api.Auth;

internal static class AuthSetup
{
    public const string ManagerPolicy = "Manager";

    public static IServiceCollection AddCookieLogin(this IServiceCollection services, IHostEnvironment environment)
    {
        // Over plain http a browser drops a Secure cookie, and local runs use http.
        var secure = environment.IsDevelopmentOrDemo()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "workorders.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = secure;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;

                // The default is a redirect to a login page. The Angular app needs the status code.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
                options.Events.OnValidatePrincipal = RejectStaleSessionAsync;
            });

        services.AddAntiforgery(options =>
        {
            // The names Angular looks for by default are XSRF-TOKEN for the cookie and X-XSRF-TOKEN for the header.
            options.HeaderName = AntiforgeryCheck.HeaderName;
            options.Cookie.Name = "workorders.antiforgery";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = secure;
        });

        // Every endpoint needs a login unless it says AllowAnonymous.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())
            .AddPolicy(ManagerPolicy, policy => policy.RequireRole(nameof(Role.Manager)));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        return services;
    }

    /// <summary>
    /// The cookie holds the role for up to 8 hours. Without this check a deactivated user would stay logged in.
    /// </summary>
    private static async Task RejectStaleSessionAsync(CookieValidatePrincipalContext context)
    {
        var http = context.HttpContext;

        // A request that needs no login must not depend on this lookup: an endpoint that allows
        // anonymous access, or a path with no endpoint at all. The health check has to answer 503
        // and a wrong address 404, not fail, when the database is down.
        var endpoint = http.GetEndpoint();
        if (endpoint is null || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return;
        }

        var principal = context.Principal;
        var stillGood =
            Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && Enum.TryParse<Role>(principal?.FindFirstValue(ClaimTypes.Role), out var role)
            && await http.RequestServices
                .GetRequiredService<CheckSessionHandler>()
                .HandleAsync(userId, role, http.RequestAborted);

        if (!stillGood)
        {
            context.RejectPrincipal();
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    /// <summary>What goes into the cookie: who the user is and the role.</summary>
    public static ClaimsPrincipal ToPrincipal(this CurrentUserResponse user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));
}
