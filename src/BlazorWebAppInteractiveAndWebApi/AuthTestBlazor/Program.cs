using MudBlazor.Services;
using AuthTestBlazor.Components;
using AuthTestBlazor.Authorization;
using NIS.Keycloak.Blazor.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMudServices();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddNisKeycloakAuthentication(builder.Configuration);
builder.Services.AddNisKeycloakApiClient(builder.Configuration, "ApiClient");
builder.Services.AddApplicationPolicies(builder.Configuration);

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

app.MapNisKeycloakAuthEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
