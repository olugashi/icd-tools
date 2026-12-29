namespace Icd.Host.Api;

/// <summary>
/// Rejects requests that a website in the user's browser could send to this program:
/// requests from another origin, and requests with a foreign host name (DNS rebinding).
/// </summary>
public static class LocalRequestGuard
{
    public static void UseLocalRequestGuard(this WebApplication app) => app.Use(async (context, next) =>
    {
        var request = context.Request;
        var origin = request.Headers.Origin.ToString();
        if (request.Host.Host is not ("127.0.0.1" or "localhost")
            || (origin != "" && origin != $"{request.Scheme}://{request.Host}")
            || request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
        {
            // A link from another site may open the start page, but nothing else.
            var opensPage = request.Host.Host is "127.0.0.1" or "localhost" && HttpMethods.IsGet(request.Method)
                && request.Headers["Sec-Fetch-Mode"] == "navigate" && !request.Path.StartsWithSegments("/api");
            if (!opensPage)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }

        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        await next();
    });
}
