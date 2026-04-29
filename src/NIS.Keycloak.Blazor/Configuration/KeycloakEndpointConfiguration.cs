using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NIS.Keycloak.Blazor.Configuration;

/// <summary>
/// Extension methods for mapping Keycloak authentication endpoints.
/// </summary>
public static class KeycloakEndpointConfiguration
{
    /// <summary>
    /// Maps <c>/login</c> (OIDC challenge) and <c>/logout</c> (cookie + OIDC sign-out) endpoints.
    /// </summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The endpoint route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapNisKeycloakAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/login", (string? returnUrl = "/") =>
            Results.Challenge(
                new AuthenticationProperties { RedirectUri = returnUrl },
                authenticationSchemes: [OpenIdConnectDefaults.AuthenticationScheme]));

        app.MapGet("/logout", (string? returnUrl = "/") =>
            Results.SignOut(
                new AuthenticationProperties { RedirectUri = returnUrl },
                authenticationSchemes: [
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    OpenIdConnectDefaults.AuthenticationScheme
                ]));

        return app;
    }
}
