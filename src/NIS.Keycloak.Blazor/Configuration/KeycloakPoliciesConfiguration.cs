using Microsoft.AspNetCore.Authorization;

namespace NIS.Keycloak.Blazor.Configuration;

/// <summary>
/// Extension methods for defining role-based authorization policies.
/// </summary>
public static class KeycloakPoliciesConfiguration
{
    /// <summary>
    /// Adds a policy that requires the user to have any of the specified roles.
    /// </summary>
    /// <param name="builder">The authorization builder.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="roles">One or more role names.</param>
    /// <returns>The authorization builder for chaining.</returns>
    public static AuthorizationBuilder AddAppPolicy(
        this AuthorizationBuilder builder,
        string policyName,
        params string[] roles)
    {
        builder.AddPolicy(policyName, policy => policy.RequireRole(roles));
        return builder;
    }
}
