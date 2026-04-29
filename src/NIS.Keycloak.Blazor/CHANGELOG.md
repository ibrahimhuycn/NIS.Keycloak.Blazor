# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-04-29

### Added
- Initial release with Keycloak OIDC authentication for Blazor Server
- `AddNisKeycloakAuthentication` extension with automatic role mapping from access token
- `AddNisKeycloakApiClient` extension for downstream API calls with Bearer token forwarding
- `AddAppPolicy` helper for role-based authorization policies
- `KeycloakTokenHelper` for JWT payload decoding and role extraction
- `AccessTokenAccessor` scoped service for prerender-to-circuit token bridging
- `ApiAccessTokenHandler` DelegatingHandler for automatic Bearer header injection
- Debug token view component in separate `NIS.Keycloak.Blazor.Debug` RCL
- NuGet packaging with Source Link and symbol packages
