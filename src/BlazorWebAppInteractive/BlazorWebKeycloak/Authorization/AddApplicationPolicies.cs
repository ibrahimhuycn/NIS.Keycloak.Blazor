using Microsoft.AspNetCore.Authorization;
using NIS.Keycloak.Blazor.Configuration;

namespace BlazorWebKeycloak.Authorization;

public static class AuthorizationPolicies
{
    public static IServiceCollection AddApplicationPolicies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddAuthorizationBuilder()
            .AddAppPolicy("ViewWeather", "claim:view-weather");

        return services;
    }
}
