# Keycloak Authentication & Authorization for .NET 10 Blazor Server

This guide explains how to configure a .NET 10 Blazor Server application to authenticate and authorize users via **Keycloak** using the **Keycloak.AuthServices** libraries.

---

## Table of Contents

1. [Prerequisites](#prerequisites)
2. [Keycloak Client Configuration](#keycloak-client-configuration)
3. [NuGet Packages](#nuget-packages)
4. [appsettings.json](#appsettingsjson)
5. [Program.cs — Authentication & Authorization](#programcs--authentication--authorization)
6. [Routes.razor — Enforce Authorization](#routesrazor--enforce-authorization)
7. [Imports.razor](#importsrazor)
8. [Protecting Pages](#protecting-pages)
9. [Navigation & Conditional UI](#navigation--conditional-ui)
10. [Troubleshooting](#troubleshooting)

---

## Prerequisites

- A running **Keycloak** instance
- A **realm** (e.g. `TestRealm`)
- A **public client** configured in Keycloak for your Blazor app
- At least one user with the required client role assigned

---

## Keycloak Client Configuration

Based on the Keycloak Admin Console, configure your client as follows:

### Settings Tab

| Setting | Value |
|---------|-------|
| **Client ID** | `test-blazor-server-0238a4e3-c633-4d00-bd5c-6b0a43233eb8` |
| **Root URL** | `https://localhost:7099` |
| **Home URL** | `https://localhost:7099` |
| **Valid redirect URIs** | `https://localhost:7099/*` |
| **Valid post logout redirect URIs** | `https://localhost:7099/*` |
| **Web origins** | `https://localhost:7099` |
| **Client authentication** | **Off** (public client) |
| **Standard flow** | **On** |
| **Implicit flow** | **Off** |
| **PKCE Method** | **S256** |

### Login / Logout Settings

| Setting | Value |
|---------|-------|
| **Front-channel logout** | **On** |
| **Front-channel logout session required** | **On** |

> **Why:** Front-channel logout ensures the browser is redirected to Keycloak to destroy the SSO session. `Front-channel logout session required` forces Keycloak to require the `id_token_hint` parameter during logout.

### Roles Tab

Create a client role for your application. Example:

| Role Name |
|-----------|
| `claim:view-weather` |

> **Why:** Client roles are scoped to this specific application, unlike realm roles which are global.

### User Role Mapping

Assign the client role to your test user under **Users → {user} → Role mapping**.

---

## NuGet Packages

Add these packages to your `.csproj`:

```xml
<PackageReference Include="Keycloak.AuthServices.Authentication" Version="3.0.0-rc.1" />
<PackageReference Include="Keycloak.AuthServices.Authorization" Version="3.0.0-rc.1" />
```

> **Why:**
> - `Authentication` provides `AddKeycloakWebAppAuthentication` which configures OIDC + Cookie authentication.
> - `Authorization` provides `AddKeycloakAuthorization` which adds RBAC policies and maps Keycloak roles to ASP.NET Core claims.

---

## appsettings.json

```json
{
  "Keycloak": {
    "realm": "TestRealm",
    "auth-server-url": "https://sso.nis.mv/",
    "ssl-required": "none",
    "resource": "test-blazor-server-0238a4e3-c633-4d00-bd5c-6b0a43233eb8",
    "verify-token-audience": true,
    "EnableRolesMapping": "ResourceAccess",
    "credentials": {
      "secret": ""
    },
    "confidential-port": 0
  }
}
```

### Key Settings Explained

| Setting | Explanation |
|---------|-------------|
| `realm` | The Keycloak realm users authenticate against. |
| `auth-server-url` | Base URL of your Keycloak server. |
| `resource` | Your **Client ID** in Keycloak. |
| `verify-token-audience` | Validates that the token `aud` claim matches your client ID. Ensure an Audience Mapper exists in Keycloak, or disable this. |
| `EnableRolesMapping` | **Crucial for RBAC.** Transforms Keycloak's `resource_access.{client}.roles` JSON into standard ASP.NET Core `role` claims. |

> **Why `EnableRolesMapping: ResourceAccess`?**
> By default, Keycloak embeds roles inside nested JSON (`resource_access.{client}.roles`). ASP.NET Core does not understand this structure. Enabling `ResourceAccess` mapping extracts those roles into flat `role` claims that `[Authorize]` policies and `AuthorizeView` can evaluate natively.

---

## Program.cs — Authentication & Authorization

```csharp
using Keycloak.AuthServices.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using MudBlazor.Services;
using BlazorWebKeycloak.Authorization;
using BlazorWebKeycloak.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMudServices();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// 1. Keycloak OIDC + Cookie Authentication
builder.Services.AddKeycloakWebAppAuthentication(builder.Configuration);

// 2. Keycloak Authorization + Policies (defined in Authorization/AuthorizationPolicies.cs)
builder.Services.AddKeycloakAuthorizationPolicies(builder.Configuration);

// 3. OIDC Options
builder.Services.Configure<OpenIdConnectOptions>(
    OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    options.RequireHttpsMetadata = false;
    options.ResponseType = OpenIdConnectResponseType.Code;
    options.UsePkce = true;
    options.Scope.Add("openid");
    options.Scope.Add("profile");
    options.GetClaimsFromUserInfoEndpoint = true;
    options.SaveTokens = true;
    options.TokenValidationParameters.NameClaimType = "preferred_username";
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseHttpsRedirection();
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

// 4. Login / Logout Endpoints
app.MapGet("/login", (string? returnUrl = "/") =>
    Results.Challenge(
        new AuthenticationProperties { RedirectUri = returnUrl },
        authenticationSchemes: new[] { OpenIdConnectDefaults.AuthenticationScheme }));

app.MapGet("/logout", (string? returnUrl = "/") =>
    Results.SignOut(
        new AuthenticationProperties { RedirectUri = returnUrl },
        authenticationSchemes: new[] {
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme
        }));

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
```

### Step-by-Step Reasoning

#### 1. `AddKeycloakWebAppAuthentication`

This sets up two authentication schemes:
- **OpenID Connect (OIDC)** — for the initial login handshake with Keycloak.
- **Cookie** — for maintaining the authenticated session across Blazor renders and page navigations.

> **Why two schemes?**
> OIDC is stateless and requires redirecting to Keycloak on every request. Cookies allow the app to remember the user after the initial OIDC login completes.

#### 2. `AddKeycloakAuthorizationPolicies`

Policies are defined in a separate class so `Program.cs` stays clean even as the number of policies grows. See the [Scaling to Hundreds of Policies](#scaling-to-hundreds-of-policies) section for details.

The policy uses `RequireResourceRoles` which inspects the `resource_access.{client}.roles` claim in the Keycloak token.

> **Why not `RequireRole`?**
> `RequireRole` checks flat `role` claims in the identity. It only works **after** `EnableRolesMapping` transforms the nested Keycloak JSON into flat claims. `RequireResourceRoles` reads the raw token structure directly, so it works even without mapping.

#### 3. OIDC Options

| Option | Reason |
|--------|--------|
| `ResponseType = Code` | Forces **pure Authorization Code flow**. ASP.NET Core defaults to Hybrid (`code id_token`), which Keycloak treats as Implicit flow. Since Implicit flow is disabled in Keycloak, login fails with `unauthorized_client`. |
| `UsePkce = true` | Enables PKCE with **S256** challenge method. Required for public clients (no secret). |
| `Scope.Add("profile")` | Requests additional user claims (name, email) from Keycloak. |
| `GetClaimsFromUserInfoEndpoint = true` | Enriches the `ClaimsPrincipal` by calling Keycloak's UserInfo endpoint after token exchange. |
| `SaveTokens = true` | **Essential for logout.** Stores the `id_token` in the authentication session so it can be sent as `id_token_hint` to Keycloak during sign-out. Without this, Keycloak rejects logout with `Missing parameters: id_token_hint`. |
| `NameClaimType = "preferred_username"` | Maps `User.Identity.Name` to the Keycloak username instead of the internal subject ID. |

#### 4. Login / Logout Endpoints

We explicitly map minimal API endpoints for `/login` and `/logout`.

> **Why not rely on the OIDC middleware alone?**
> Blazor Server apps need predictable URLs for navigation links (`<MudNavLink Href="login">`). Minimal API endpoints give us full control over the challenge/sign-out behavior and return URL handling.

- `/login` issues a `Challenge` using the **OIDC** scheme, redirecting the browser to Keycloak.
- `/logout` issues a `SignOut` using **both** Cookie and OIDC schemes. The OIDC sign-out triggers a redirect to Keycloak's logout endpoint with the `id_token_hint`, terminating the SSO session.

---

## Routes.razor — Enforce Authorization

Replace `RouteView` with `AuthorizeRouteView` and wrap the router in `CascadingAuthenticationState`:

```razor
<CascadingAuthenticationState>
    <Router AppAssembly="typeof(Program).Assembly" NotFoundPage="typeof(Pages.NotFound)">
        <Found Context="routeData">
            <AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(Layout.MainLayout)">
                <NotAuthorized>
                    @if (context.User.Identity?.IsAuthenticated != true)
                    {
                        <MudText Typo="Typo.h5" Class="ma-4">
                            Please <MudLink Href="login">log in</MudLink> to access this resource.
                        </MudText>
                    }
                    else
                    {
                        <MudText Typo="Typo.h5" Class="ma-4">You are not authorized to access this resource.</MudText>
                    }
                </NotAuthorized>
            </AuthorizeRouteView>
            <FocusOnNavigate RouteData="routeData" Selector="h1" />
        </Found>
    </Router>
</CascadingAuthenticationState>
```

> **Why `CascadingAuthenticationState`?**
> It exposes the authenticated user's `ClaimsPrincipal` to all descendant components via the `CascadingAuthenticationState` context. Without it, `AuthorizeRouteView` and `AuthorizeView` cannot evaluate policies.

> **Why `AuthorizeRouteView`?**
> It intercepts routing and checks `[Authorize]` or policy requirements before rendering the page. If unauthorized, it renders the `NotAuthorized` template instead.

---

## Imports.razor

Add the authorization namespaces:

```razor
@using Microsoft.AspNetCore.Authorization
@using Microsoft.AspNetCore.Components.Authorization
```

> **Why?**
> `Authorize` attribute and `AuthorizeView` component require these namespaces.

---

## Protecting Pages

Use the `[Authorize]` attribute with your policy name:

```razor
@page "/weather"
@rendermode InteractiveServer
@attribute [Authorize(Policy = "ViewWeather")]
```

> **Why `Policy` and not `Roles`?**
> `RequireResourceRoles` is a custom Keycloak policy. The standard `[Authorize(Roles = "...")]` only works if `EnableRolesMapping` is enabled and the role names are flat strings. Using named policies is more explicit and works with both mapped and unmapped claims.

---

## Navigation & Conditional UI

Show or hide navigation links based on authentication and authorization:

```razor
<MudNavMenu>
    <MudNavLink Href="" Match="NavLinkMatch.All" Icon="@Icons.Material.Filled.Home">Home</MudNavLink>
    <MudNavLink Href="counter" Match="NavLinkMatch.Prefix" Icon="@Icons.Material.Filled.Add">Counter</MudNavLink>

    <AuthorizeView Policy="ViewWeather">
        <Authorized>
            <MudNavLink Href="weather" Match="NavLinkMatch.Prefix" Icon="@Icons.Material.Filled.List">Weather</MudNavLink>
        </Authorized>
    </AuthorizeView>

    <AuthorizeView>
        <Authorized>
            <MudNavLink Href="logout" Icon="@Icons.Material.Filled.Logout">
                Logout (@context.User.Identity?.Name)
            </MudNavLink>
        </Authorized>
        <NotAuthorized>
            <MudNavLink Href="login" Icon="@Icons.Material.Filled.Login">Login</MudNavLink>
        </NotAuthorized>
    </AuthorizeView>
</MudNavMenu>
```

> **Why `AuthorizeView`?**
> It conditionally renders UI based on the user's authentication state or policy evaluation, without requiring a page redirect. `context.User` gives access to the full `ClaimsPrincipal`.

---

## Scaling to Hundreds of Policies

As your application grows, registering every policy inline in `Program.cs` becomes unmaintainable. Below are three approaches, ordered from simplest to most dynamic.

---

### Approach 1: Extension Method Pattern (Recommended)

Extract all policy registration into a dedicated static class. This keeps `Program.cs` to a single line while keeping policies in one discoverable location.

**`Authorization/AuthorizationPolicies.cs`**

```csharp
using Keycloak.AuthServices.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace BlazorWebKeycloak.Authorization;

public static class AuthorizationPolicies
{
    public static IServiceCollection AddKeycloakAuthorizationPolicies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddKeycloakAuthorization(configuration);

        services.AddAuthorizationBuilder()
            // Weather module
            .AddPolicy("ViewWeather", policy =>
                policy.RequireResourceRoles("claim:view-weather"))

            // Admin module
            .AddPolicy("ViewAdminDashboard", policy =>
                policy.RequireRealmRoles("admin"))

            // Reports module
            .AddPolicy("EditReports", policy =>
                policy.RequireResourceRoles("report:edit"))
            .AddPolicy("ViewReports", policy =>
                policy.RequireResourceRoles("report:view"))

            // Add more policies here...
            ;

        return services;
    }
}
```

**Usage in `Program.cs`:**

```csharp
builder.Services.AddKeycloakAuthorizationPolicies(builder.Configuration);
```

> **Why this works best:**
> - Policies remain **compile-time safe** — typos in policy names are caught by the compiler.
> - You can **group policies by feature** using `#region` or separate partial classes if the file grows large.
> - No external dependencies or reflection needed.

---

### Approach 2: Configuration-Driven Policies

If your policies follow a predictable pattern (e.g. one role per policy), you can define them in `appsettings.json` and load them at startup.

**`appsettings.json`**

```json
{
  "Policies": {
    "ViewWeather": { "resourceRoles": [ "claim:view-weather" ] },
    "ViewAdminDashboard": { "realmRoles": [ "admin" ] },
    "EditReports": { "resourceRoles": [ "report:edit" ] }
  }
}
```

**`Authorization/ConfigurationPolicyLoader.cs`**

```csharp
using Keycloak.AuthServices.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace BlazorWebKeycloak.Authorization;

public static class ConfigurationPolicyLoader
{
    public static IServiceCollection AddConfigurationDrivenPolicies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddKeycloakAuthorization(configuration);
        var builder = services.AddAuthorizationBuilder();

        var policies = configuration.GetSection("Policies").GetChildren();
        foreach (var policySection in policies)
        {
            var policyName = policySection.Key;
            var resourceRoles = policySection.GetSection("resourceRoles").Get<string[]>();
            var realmRoles = policySection.GetSection("realmRoles").Get<string[]>();

            builder.AddPolicy(policyName, policy =>
            {
                if (resourceRoles?.Length > 0)
                    policy.RequireResourceRoles(resourceRoles);
                if (realmRoles?.Length > 0)
                    policy.RequireRealmRoles(realmRoles);
            });
        }

        return services;
    }
}
```

> **When to use:**
> - You need to add or rename policies without redeploying code.
> - Policies are simple one-to-one mappings with roles.
> - **Trade-off:** You lose IntelliSense for policy names in `[Authorize(Policy = "...")]`.

---

### Approach 3: Custom `IAuthorizationPolicyProvider` (Fully Dynamic)

If policies are stored in a database or need to change at runtime, implement a custom policy provider.

```csharp
public class KeycloakDynamicPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public KeycloakDynamicPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallback = new DefaultAuthorizationPolicyProvider(options);
    }

    public async Task<AuthorizationPolicy> GetPolicyAsync(string policyName)
    {
        // Example: policyName = "resource:claim:view-weather"
        // or fetch from DB / Keycloak itself
        if (policyName.StartsWith("resource:"))
        {
            var role = policyName["resource:".Length..];
            var policy = new AuthorizationPolicyBuilder();
            policy.AddRequirements(new DecisionRequirement(role));
            return policy.Build();
        }

        return await _fallback.GetPolicyAsync(policyName);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync()
        => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy> GetFallbackPolicyAsync()
        => _fallback.GetFallbackPolicyAsync();
}
```

Register it:

```csharp
builder.Services.AddSingleton<IAuthorizationPolicyProvider, KeycloakDynamicPolicyProvider>();
```

> **When to use:**
> - Policies are managed by non-developers through an admin UI.
> - You have hundreds of policies that change frequently.
> - **Trade-off:** More complex, harder to debug, and you must ensure the provider is fast (cached) because it runs on every authorization check.

---

### Comparison

| Approach | Best For | Compile-Time Safety | Runtime Flexibility |
|----------|----------|--------------------|---------------------|
| **Extension Method** | Most applications | Yes | No |
| **Configuration-Driven** | Simple role mappings, ops-managed | No | Yes |
| **Custom Provider** | Highly dynamic, admin-driven rules | No | Full |

For the majority of Blazor Server apps using Keycloak, the **Extension Method Pattern** provides the best balance of maintainability, type safety, and simplicity.

---

## Troubleshooting

### `unauthorized_client` — Implicit flow is disabled

**Cause:** Default OIDC response type is `code id_token` (Hybrid). Keycloak treats `id_token` from the authorization endpoint as Implicit flow.

**Fix:**
```csharp
options.ResponseType = OpenIdConnectResponseType.Code;
```

---

### `Missing parameters: id_token_hint` on logout

**Cause:** Keycloak `Front-channel logout session required` is On, but ASP.NET Core did not store the ID token.

**Fix:**
```csharp
options.SaveTokens = true;
```

---

### 401 Unauthorized after login

**Cause 1:** Audience validation fails. Token `aud` claim does not match the `resource` (Client ID).

**Fix:** In Keycloak, go to **Client → Client Scopes → {client_id}-dedicated → Mappers → Add Audience Mapper**. Or disable validation:
```json
"verify-token-audience": false
```

**Cause 2:** Roles are present in the token but not mapped to ASP.NET Core claims.

**Fix:** Ensure `EnableRolesMapping` is set:
```json
"EnableRolesMapping": "ResourceAccess"
```

---

### Policy always fails even with correct role

Enable debug logging in `appsettings.Development.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Keycloak.AuthServices": "Debug",
      "Keycloak.AuthServices.Authorization": "Trace"
    }
  }
}
```

Check that the role exists under `resource_access.{client_id}.roles` in the decoded access token (use [jwt.io](https://jwt.io)).

---

## Summary

| Concern | Implementation |
|---------|----------------|
| **Authentication** | `AddKeycloakWebAppAuthentication` (OIDC + Cookie) |
| **Authorization** | `AddKeycloakAuthorization` + named policies with `RequireResourceRoles` |
| **Role Claims** | `EnableRolesMapping: ResourceAccess` in config |
| **Standard Flow Only** | `ResponseType = Code` in OIDC options |
| **PKCE S256** | `UsePkce = true` (default for code flow) |
| **Logout with Front-Channel** | `SaveTokens = true` to provide `id_token_hint` |
| **Username Display** | `NameClaimType = "preferred_username"` |
| **UI Authorization** | `AuthorizeView` and `AuthorizeRouteView` |
