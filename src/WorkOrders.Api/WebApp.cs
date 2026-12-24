using System.Text.RegularExpressions;

namespace WorkOrders.Api;

/// <summary>
/// Serves the built Angular app from the web root. The Docker image has these files.
/// A local run has none, because the Angular dev server serves them.
/// </summary>
internal static partial class WebApp
{
    private const string StartPage = "/index.html";

    /// <summary>
    /// Goes before the login check: the files and the page addresses are public.
    /// The data behind them comes from /api, which is not touched here.
    /// </summary>
    public static void UseWebApp(this WebApplication app)
    {
        if (!app.Environment.WebRootFileProvider.GetFileInfo(StartPage).Exists)
        {
            return;
        }

        // Angular does the routing in the browser, so every page address gets the same start page.
        app.Use((context, next) =>
        {
            if (IsBrowserRead(context.Request) && !Path.HasExtension(context.Request.Path.Value))
            {
                context.Request.Path = StartPage;
            }

            return next(context);
        });

        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = file =>
                file.Context.Response.Headers.CacheControl = HashedName().IsMatch(file.File.Name)
                    ? "public, max-age=31536000, immutable"
                    : "no-cache",
        });

        // What is left is a file that doesn't exist. The start page as the answer would be run as a script.
        app.Use((context, next) =>
        {
            if (!IsBrowserRead(context.Request))
            {
                return next(context);
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
    }

    private static bool IsBrowserRead(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !request.Path.StartsWithSegments("/api");

    // The Angular build puts eight characters of a content hash into the name, like main-JLOTJY7S.js
    // or chunk-C_aPkJ2b.js. A new version has a new name, so the old one can stay in the browser cache.
    [GeneratedRegex(@"-[A-Za-z0-9_-]{8}\.[a-z0-9]+$")]
    private static partial Regex HashedName();
}
