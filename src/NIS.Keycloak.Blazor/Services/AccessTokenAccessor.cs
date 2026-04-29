namespace NIS.Keycloak.Blazor.Services;

/// <summary>
/// A scoped service that bridges the Keycloak access token from server-side prerendering
/// into the interactive Blazor circuit.
/// </summary>
public class AccessTokenAccessor
{
    /// <summary>
    /// Gets or sets the current OAuth access token.
    /// </summary>
    public string? AccessToken { get; set; }
}
