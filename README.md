# NIS.Keycloak.Blazor

Production-ready Keycloak authentication and authorization library for .NET 10 Blazor Server applications.

## Overview

This repository contains a complete solution for integrating Keycloak OIDC authentication with Blazor Server apps, including:

- **NIS.Keycloak.Blazor** - Reusable NuGet package for Keycloak authentication
- **NIS.Keycloak.Blazor.Debug** - Debug utilities and token inspection components
- **Sample Applications** - Working examples of Blazor apps with Keycloak integration

## Features

- **OIDC + Cookie Authentication** - Secure login flow with Keycloak
- **Role-Based Access Control (RBAC)** - Map Keycloak realm and resource roles to ASP.NET Core claims
- **Authorization Policies** - Declarative policy-based authorization
- **Blazor Integration** - Cascading authentication state and `AuthorizeView` support
- **PKCE Support** - Secure public client authentication
- **Front-Channel Logout** - Proper SSO session termination

## Quick Start

### 1. Install the NuGet Package

```bash
dotnet add package NIS.Keycloak.Blazor
```

### 2. Configure appsettings.json

```json
{
  "Keycloak": {
    "Realm": "TestRealm",
    "AuthServerUrl": "https://sso.testkeycloakserver.com/",
    "SslRequired": "none",
    "Resource": "test-blazor-server-0238a4e3-c633-4d00-bd5c-6b0a43233eb8",
    "VerifyTokenAudience": true,
    "EnableRolesMapping": "ResourceAccess",
    "Credentials": {
      "Secret": "asdakjsdhtqwe8gasdjkjuj"
    },
    "confidentialPort": 0,
    "_comment_RequireHttpsMetadata": "Only set to false in local development. Disabling in production exposes to MITM attacks.",
    "RequireHttpsMetadata": true
  }
}
```

### 3. Register Services in Program.cs

```csharp
using Keycloak.AuthServices.Authentication;

// Add Keycloak OIDC + Cookie authentication
builder.Services.AddKeycloakWebAppAuthentication(builder.Configuration);

// Add authorization policies
builder.Services.AddKeycloakAuthorization(builder.Configuration);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("ViewWeather", policy =>
        policy.RequireResourceRoles("claim:view-weather"));
```

### 4. Protect Your Blazor Pages

```razor
@page "/weather"
@attribute [Authorize(Policy = "ViewWeather")]
```

## Project Structure

```
src/
├── NIS.Keycloak.Blazor/              # Main NuGet package
├── NIS.Keycloak.Blazor.Debug/        # Debug utilities package
├── BlazorWebAppInteractive/          # Sample: Interactive Blazor app
└── BlazorWebAppInteractiveAndWebApi/ # Sample: Blazor + Web API

docs/
├── Keycloak-Blazor-Server-Setup.md   # Complete setup guide
└── skills/                           # Additional documentation
```

## Documentation

- [Complete Setup Guide](docs/Keycloak-Blazor-Server-Setup.md) - Step-by-step configuration instructions
- [Keycloak Client Configuration](docs/test-blazor-server-[keycloak-client-config].json) - Sample Keycloak client config

## Requirements

- .NET 10.0 or later
- Keycloak 20+ (tested with 24+)

## License

GPL-3.0-only

## Contributing

Contributions are welcome! Please ensure your code follows the existing patterns and includes appropriate tests.
