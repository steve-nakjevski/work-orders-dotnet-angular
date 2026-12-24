namespace WorkOrders.Api;

internal static class SecurityHeaders
{
    // Scripts, fonts and requests only from this app. Styles may be inline, because Angular adds
    // the styles of a component as a style element and Angular Material sets style attributes.
    private const string ContentSecurityPolicy =
        "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; "
        + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>
    /// Goes first, so error answers have the headers too. Strict-Transport-Security is not here:
    /// the app speaks http, and the proxy that ends TLS in front of it sets that header.
    /// </summary>
    public static void UseSecurityHeaders(this WebApplication app)
    {
        // The page to try the API loads its script from another host, and it exists in Development only.
        var withPolicy = !app.Environment.IsDevelopment();

        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            headers.XFrameOptions = "DENY";
            if (withPolicy)
            {
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
            }

            return next(context);
        });
    }
}
