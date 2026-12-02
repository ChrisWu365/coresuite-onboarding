using CoreSuite.Api.Auth;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

builder.Services.AddIdentityModule();
builder.Services.AddHrModule();
builder.AddCoreSuiteAuth();

var app = builder.Build();

if (!AuthSetup.IsOpenApiBuild)
{
    await app.Services.InitializeIdentityModuleAsync();
}

// First in the pipeline: behind Caddy the request must look like https://<DOMAIN> to everything after it
// (OpenIddict issuer, redirect URIs, secure cookies).
app.UseForwardedHeaders();

// Unhandled exceptions and bare error status codes are returned as RFC 7807 ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapHealthChecks("/api/health");
app.MapControllers();
app.MapRazorPages();

await app.RunAsync();
