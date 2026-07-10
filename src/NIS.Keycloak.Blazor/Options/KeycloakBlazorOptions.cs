using System.Security.Claims;

namespace NIS.Keycloak.Blazor.Options;

/// <summary>
/// Custom configuration options for the NIS Keycloak Blazor authentication integration.
/// This class only contains settings specific to this library; Keycloak server
/// connection parameters (realm, URL, client ID, secret) are read directly by
/// <c>Keycloak.AuthServices.Authentication</c> from the same <c>Keycloak</c> section.
/// </summary>
public class KeycloakBlazorOptions
{
    /// <summary>
    /// The configuration section name used in <c>appsettings.json</c>.
    /// </summary>
    public const string SectionName = "Keycloak";

    /// <summary>
    /// Whether HTTPS is required for OIDC metadata endpoints.
    /// Defaults to <c>true</c>. Only disable in local development.
    /// </summary>
    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>
    /// The claim type used as the user name. Defaults to <c>preferred_username</c>.
    /// </summary>
    public string NameClaimType { get; set; } = "preferred_username";

    /// <summary>
    /// The claim type used for role checks. Defaults to <see cref="ClaimTypes.Role"/>.
    /// </summary>
    public string RoleClaimType { get; set; } = ClaimTypes.Role;

    /// <summary>
    /// The OAuth scopes to request during authentication. Defaults to <c>openid</c> and <c>profile</c>.
    /// </summary>
    public List<string> Scopes { get; set; } = ["openid", "profile"];

    /// <summary>
    /// Whether to map Keycloak realm and resource roles from the access token
    /// into standard ASP.NET Core role claims. Defaults to <c>true</c>.
    /// </summary>
    public bool MapRolesFromAccessToken { get; set; } = true;

    /// <summary>
    /// Optional path of a consumer-owned page that renders when an OpenID Connect
    /// challenge fails because the identity provider rejected the request
    /// (for example an unregistered <c>redirect_uri</c>).
    /// <para>
    /// When <c>null</c> or empty (the default), the library renders a minimal,
    /// framework-free HTML response inline, so no route is required. When set,
    /// the consumer takes ownership of the page (which must allow anonymous
    /// access); the library redirects to it. If a request to this path itself
    /// fails the challenge, the library falls back to the inline response to
    /// avoid a redirect loop.
    /// </para>
    /// </summary>
    public string? SsoErrorPath { get; set; }
}
