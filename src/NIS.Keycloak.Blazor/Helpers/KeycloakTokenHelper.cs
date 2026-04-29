using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace NIS.Keycloak.Blazor.Helpers;

/// <summary>
/// Provides utilities for decoding JWT payloads and extracting Keycloak realm and resource roles.
/// </summary>
public class KeycloakTokenHelper
{
    private readonly ILogger<KeycloakTokenHelper> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="KeycloakTokenHelper"/> class.
    /// </summary>
    /// <param name="loggerFactory">The logger factory used to create a typed logger.</param>
    public KeycloakTokenHelper(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<KeycloakTokenHelper>();
    }

    /// <summary>
    /// Decodes the payload section of a JWT string into indented JSON.
    /// </summary>
    /// <param name="jwt">The JWT string.</param>
    /// <returns>The decoded payload as indented JSON, or <c>null</c> if the JWT is malformed.</returns>
    public string? DecodeJwtPayload(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length != 3)
        {
            _logger.LogWarning("JWT does not contain three parts (header.payload.signature)");
            return null;
        }

        var payload = parts[1];
        payload = payload.Replace('-', '+').Replace('_', '/');
        var pad = payload.Length % 4;
        if (pad == 2) payload += "==";
        else if (pad == 3) payload += "=";

        try
        {
            var bytes = Convert.FromBase64String(payload);
            var json = System.Text.Encoding.UTF8.GetString(bytes);
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to decode JWT payload");
            return null;
        }
    }

    /// <summary>
    /// Extracts realm roles from a JWT payload and adds them as <see cref="ClaimTypes.Role"/> claims.
    /// </summary>
    /// <param name="identity">The claims identity to augment.</param>
    /// <param name="payloadJson">The decoded JWT payload JSON.</param>
    public void AddRealmRoles(ClaimsIdentity identity, string payloadJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (!doc.RootElement.TryGetProperty("realm_access", out var realmAccess))
                return;
            if (!realmAccess.TryGetProperty("roles", out var roles))
                return;

            foreach (var role in roles.EnumerateArray())
            {
                var r = role.GetString();
                if (!string.IsNullOrEmpty(r) && !identity.HasClaim(ClaimTypes.Role, r))
                {
                    identity.AddClaim(new Claim(ClaimTypes.Role, r));
                    _logger.LogDebug("Added realm role claim: {Role}", r);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract realm roles from JWT payload");
        }
    }

    /// <summary>
    /// Extracts resource (client) roles from a JWT payload and adds them as <see cref="ClaimTypes.Role"/> claims,
    /// both with and without client name prefix.
    /// </summary>
    /// <param name="identity">The claims identity to augment.</param>
    /// <param name="payloadJson">The decoded JWT payload JSON.</param>
    public void AddResourceRoles(ClaimsIdentity identity, string payloadJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (!doc.RootElement.TryGetProperty("resource_access", out var resourceAccess))
                return;

            foreach (var client in resourceAccess.EnumerateObject())
            {
                if (!client.Value.TryGetProperty("roles", out var roles))
                    continue;

                foreach (var role in roles.EnumerateArray())
                {
                    var r = role.GetString();
                    if (string.IsNullOrEmpty(r))
                        continue;

                    var prefixed = $"{client.Name}:{r}";
                    if (!identity.HasClaim(ClaimTypes.Role, prefixed))
                    {
                        identity.AddClaim(new Claim(ClaimTypes.Role, prefixed));
                        _logger.LogDebug("Added resource role claim: {Role}", prefixed);
                    }

                    if (!identity.HasClaim(ClaimTypes.Role, r))
                    {
                        identity.AddClaim(new Claim(ClaimTypes.Role, r));
                        _logger.LogDebug("Added resource role claim: {Role}", r);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract resource roles from JWT payload");
        }
    }

    /// <summary>
    /// Extracts all roles (realm and resource) from a JWT payload JSON string.
    /// </summary>
    /// <param name="payloadJson">The decoded JWT payload JSON.</param>
    /// <returns>A list of role strings. Resource roles are prefixed with <c>clientName:roleName</c>.</returns>
    public List<string> ExtractRoles(string? payloadJson)
    {
        var roles = new List<string>();
        if (string.IsNullOrEmpty(payloadJson))
            return roles;

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;

            if (root.TryGetProperty("realm_access", out var realmAccess) &&
                realmAccess.TryGetProperty("roles", out var realmRoles))
            {
                foreach (var role in realmRoles.EnumerateArray())
                {
                    roles.Add(role.GetString() ?? "");
                }
            }

            if (root.TryGetProperty("resource_access", out var resourceAccess))
            {
                foreach (var client in resourceAccess.EnumerateObject())
                {
                    if (client.Value.TryGetProperty("roles", out var clientRoles))
                    {
                        foreach (var role in clientRoles.EnumerateArray())
                        {
                            roles.Add($"{client.Name}:{role.GetString()}");
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract roles from JWT payload");
        }

        return roles;
    }
}
