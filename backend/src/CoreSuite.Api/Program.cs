using CoreSuite.Api.Auth;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;
using CoreSuite.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

// Request rules live in FluentValidation validators only. Without this, MVC would also reject an empty
// non-nullable string itself, with a different message and a differently cased field key.
builder.Services.AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
builder.Services.AddRazorPages();
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

builder.Services.AddIdentityModule();
builder.Services.AddHrModule();
builder.AddCoreSuiteAuth();

// Uploaded files go to a directory outside the web root (a Docker volume at /app/storage); nothing serves it statically.
var storagePath = Path.GetFullPath(builder.Configuration["App:StoragePath"] ?? "storage", builder.Environment.ContentRootPath);
builder.Services.AddSingleton<IFileStorageService>(new LocalFileStorageService(storagePath));

var app = builder.Build();

if (!AuthSetup.IsOpenApiBuild)
{
    await app.Services.InitializeIdentityModuleAsync();
    await app.Services.InitializeHrModuleAsync();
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
