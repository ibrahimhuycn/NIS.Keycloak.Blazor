using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NIS.Keycloak.Blazor.Options;

namespace NIS.Keycloak.Blazor.Configuration;

/// <summary>
/// Catches OpenID Connect challenge-time protocol failures (such as an unregistered
/// <c>redirect_uri</c> rejected by the authorization or Pushed Authorization Request
/// endpoint) and renders a friendly response instead of letting the raw
/// <see cref="OpenIdConnectProtocolException"/> crash the request pipeline.
/// </summary>
public sealed class KeycloakSsoErrorMiddleware
{
    private const string DefaultCallbackPath = "/signin-oidc";

    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<KeycloakSsoErrorMiddleware> _logger;
    private readonly KeycloakBlazorOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="KeycloakSsoErrorMiddleware"/> class.
    /// </summary>
    public KeycloakSsoErrorMiddleware(
        RequestDelegate next,
        IHostEnvironment environment,
        ILogger<KeycloakSsoErrorMiddleware> logger,
        IOptions<KeycloakBlazorOptions> options)
    {
        _next = next;
        _environment = environment;
        _logger = logger;
        _options = options.Value;
    }

    /// <summary>
    /// Invokes the middleware, handling any OpenID Connect challenge failure.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OpenIdConnectProtocolException ex)
        {
            await HandleAsync(context, ex);
        }
    }

    private async Task HandleAsync(HttpContext context, OpenIdConnectProtocolException ex)
    {
        _logger.LogError(
            ex,
            "Keycloak OpenID Connect challenge failed: the identity provider rejected the authorization request. " +
            "This usually means the client is misconfigured on the Keycloak server (for example the redirect URI " +
            "'{RedirectUri}' is not registered in the client's Valid Redirect URIs).",
            BuildExpectedRedirectUri(context));

        if (context.Response.HasStarted)
        {
            _logger.LogWarning(
                "Cannot render the SSO error response because the response has already started; rethrowing.");
            throw ex;
        }

        var errorPath = _options.SsoErrorPath;
        var onErrorPath = !string.IsNullOrEmpty(errorPath)
            && context.Request.Path.Equals(errorPath, StringComparison.OrdinalIgnoreCase);

        // Opt-in: redirect to a consumer-owned page, unless doing so would loop
        // (i.e. the error page itself triggered the failing challenge).
        if (!string.IsNullOrEmpty(errorPath) && !onErrorPath)
        {
            context.Response.Redirect(errorPath);
            return;
        }

        // Default: render a minimal, framework-free HTML response inline.
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(BuildHtml(context, ex), context.RequestAborted);
    }

    private string BuildHtml(HttpContext context, OpenIdConnectProtocolException ex)
    {
        var encoder = HtmlEncoder.Default;
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        var sb = new StringBuilder();

        sb.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.Append("<title>Sign-in unavailable</title>");
        sb.Append("<style>");
        sb.Append("body{font-family:system-ui,Segoe UI,Roboto,Helvetica,Arial,sans-serif;");
        sb.Append("background:#f5f5f7;color:#1d1d1f;margin:0;padding:2rem;line-height:1.5}");
        sb.Append(".card{max-width:640px;margin:3rem auto;background:#fff;border-radius:12px;");
        sb.Append("box-shadow:0 2px 16px rgba(0,0,0,.08);padding:2rem}");
        sb.Append("h1{font-size:1.4rem;margin:0 0 .5rem}");
        sb.Append("code{background:#f0f0f2;padding:.15rem .4rem;border-radius:6px;font-size:.9em}");
        sb.Append("ol{padding-left:1.2rem}li{margin:.35rem 0}");
        sb.Append(".muted{color:#6e6e73;font-size:.85rem;margin-top:1.5rem}");
        sb.Append("</style></head><body><div class=\"card\">");

        if (_environment.IsDevelopment())
        {
            var redirectUri = BuildExpectedRedirectUri(context);
            sb.Append("<h1>Single sign-on is not configured correctly</h1>");
            sb.Append("<p>Keycloak rejected the sign-in request. This is a server-side client ");
            sb.Append("configuration problem, not an application bug.</p>");
            sb.Append("<p><strong>To fix it, in the Keycloak admin console open this client and:</strong></p>");
            sb.Append("<ol>");
            sb.Append("<li>Add <code>").Append(encoder.Encode(redirectUri));
            sb.Append("</code> to <em>Valid redirect URIs</em>.</li>");
            sb.Append("<li>Add the matching <em>Valid post logout redirect URIs</em> ");
            sb.Append("(for example <code>").Append(encoder.Encode(BuildBaseUri(context)));
            sb.Append("/signout-callback-oidc</code>).</li>");
            sb.Append("<li>Ensure the host matches exactly &mdash; <code>localhost</code> and ");
            sb.Append("<code>127.0.0.1</code> are different origins.</li>");
            sb.Append("<li>If the client requires Pushed Authorization Requests (PAR), confirm ");
            sb.Append("the redirect URI is registered before PAR is enforced.</li>");
            sb.Append("</ol>");
            sb.Append("<p class=\"muted\"><strong>Provider error:</strong> ");
            sb.Append(encoder.Encode(ex.Message)).Append("</p>");
        }
        else
        {
            sb.Append("<h1>Sign-in is temporarily unavailable</h1>");
            sb.Append("<p>We could not start the sign-in process. Please try again later, ");
            sb.Append("or contact your administrator if the problem persists.</p>");
        }

        sb.Append("<p class=\"muted\">Reference: <code>").Append(encoder.Encode(traceId));
        sb.Append("</code></p></div></body></html>");
        return sb.ToString();
    }

    private static string BuildExpectedRedirectUri(HttpContext context)
        => BuildBaseUri(context) + DefaultCallbackPath;

    private static string BuildBaseUri(HttpContext context)
    {
        var request = context.Request;
        return $"{request.Scheme}://{request.Host}{request.PathBase}";
    }
}

/// <summary>
/// Extension methods for enabling <see cref="KeycloakSsoErrorMiddleware"/>.
/// </summary>
public static class KeycloakSsoErrorHandlingExtensions
{
    /// <summary>
    /// Adds middleware that catches OpenID Connect challenge failures (for example an
    /// unregistered <c>redirect_uri</c>) and renders a friendly response instead of
    /// crashing. Register this <em>before</em> <c>UseAuthentication</c> /
    /// <c>UseAuthorization</c> so it wraps the challenge.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The application builder for chaining.</returns>
    public static IApplicationBuilder UseNisKeycloakSsoErrorHandling(this IApplicationBuilder app)
        => app.UseMiddleware<KeycloakSsoErrorMiddleware>();
}
