using System.Net.Http;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NIS.Keycloak.Blazor.Helpers;
using NIS.Keycloak.Blazor.Options;
using NIS.Keycloak.Blazor.Services;

namespace NIS.Keycloak.Blazor.Configuration;

/// <summary>
/// Extension methods for configuring Keycloak authentication in ASP.NET Core applications.
/// </summary>
public static class KeycloakAuthConfiguration
{
    /// <summary>
    /// Adds Keycloak WebApp authentication with role mapping from the access token.
    /// Keycloak connection settings (realm, URL, client ID, secret) are read from
    /// the <c>Keycloak</c> configuration section by <c>Keycloak.AuthServices.Authentication</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddNisKeycloakAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<KeycloakBlazorOptions>()
            .BindConfiguration(KeycloakBlazorOptions.SectionName)
            .ValidateOnStart();

        services.AddSingleton<KeycloakTokenHelper>();
        services.AddKeycloakWebAppAuthentication(configuration);

        services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IOptions<KeycloakBlazorOptions>>((options, keycloakOptionsAccessor) =>
            {
                var opts = keycloakOptionsAccessor.Value;
                options.RequireHttpsMetadata = opts.RequireHttpsMetadata;
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;

                foreach (var scope in opts.Scopes)
                {
                    if (!options.Scope.Contains(scope))
                        options.Scope.Add(scope);
                }

                options.GetClaimsFromUserInfoEndpoint = true;
                options.SaveTokens = true;
                options.TokenValidationParameters.NameClaimType = opts.NameClaimType;
                options.TokenValidationParameters.RoleClaimType = opts.RoleClaimType;

                if (opts.MapRolesFromAccessToken)
                {
                    options.Events.OnTokenValidated += context =>
                    {
                        var accessToken = context.TokenEndpointResponse?.AccessToken;
                        if (string.IsNullOrEmpty(accessToken) || context.Principal?.Identity is not ClaimsIdentity identity)
                            return Task.CompletedTask;

                        var loggerFactory = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>();
                        var helper = context.HttpContext.RequestServices.GetRequiredService<KeycloakTokenHelper>();

                        var payloadJson = helper.DecodeJwtPayload(accessToken);
                        if (string.IsNullOrEmpty(payloadJson))
                            return Task.CompletedTask;

                        var newIdentity = new ClaimsIdentity(
                            identity.Claims,
                            identity.AuthenticationType,
                            identity.NameClaimType,
                            ClaimTypes.Role);

                        helper.AddRealmRoles(newIdentity, payloadJson);
                        helper.AddResourceRoles(newIdentity, payloadJson);

                        context.Principal = new ClaimsPrincipal(newIdentity);
                        return Task.CompletedTask;
                    };
                }
            });

        services.AddHttpContextAccessor();
        services.AddScoped<Services.AccessTokenAccessor>();

        return services;
    }

    /// <summary>
    /// Registers a named <see cref="HttpClient"/> with an <see cref="ApiAccessTokenHandler"/>
    /// that forwards the Keycloak access token as a Bearer header.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="clientName">The logical name of the HttpClient.</param>
    /// <param name="baseAddressKey">The configuration key for the API base address. Defaults to <c>ApiBaseUrl</c>.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the API base address is not configured.</exception>
    public static IServiceCollection AddNisKeycloakApiClient(
        this IServiceCollection services,
        IConfiguration configuration,
        string clientName = "ApiClient",
        string? baseAddressKey = null)
    {
        var key = baseAddressKey ?? "ApiBaseUrl";
        var baseAddress = configuration[key];

        if (string.IsNullOrEmpty(baseAddress))
            throw new InvalidOperationException($"API base address not found in configuration. Checked key: '{key}'");

        services.AddTransient<Services.ApiAccessTokenHandler>();

        services.AddHttpClient(clientName, client =>
        {
            client.BaseAddress = new Uri(baseAddress);
        }).AddHttpMessageHandler<Services.ApiAccessTokenHandler>();

        return services;
    }
}
