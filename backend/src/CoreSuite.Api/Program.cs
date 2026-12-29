using System.Security.Cryptography;
using CoreSuite.Api;
using CoreSuite.Api.Auth;
using CoreSuite.Api.Observability;
using CoreSuite.Api.Tenancy;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.SharedKernel;
using CoreSuite.SharedKernel.Database;

var builder = WebApplication.CreateBuilder(args);
builder.AddCoreSuiteObservability();

// Request rules live in FluentValidation validators only. Without this, MVC would also reject an empty
// non-nullable string itself, with a different message and a differently cased field key.
builder.Services.AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
builder.Services.AddRazorPages();
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddExceptionHandler<DatabaseTimeoutExceptionHandler>();
builder.Services.AddExceptionHandler<StoredFileExceptionHandler>();
builder.Services.AddPublicRateLimiting(builder.Configuration);
builder.Services.AddAccountRateLimiting(builder.Configuration);
builder.Services.AddOpenApi(options => options.NormalizeNewlines().StripNullFromEnums().SortByName());
builder.AddCoreSuiteHealthCheck();

builder.Services.AddCoreSuiteTenancy();
builder.Services.AddIdentityModule();
builder.Services.AddHrModule();
builder.AddCoreSuiteAuth();

// Personal information (database fields and uploaded files) is encrypted with this key before it is stored.
// Read eagerly so a missing, malformed or development-only key stops startup instead of failing on the first
// candidate. The build-time OpenAPI export has no configuration and never touches data, so it gets a throwaway key.
IFieldProtector protector = AuthSetup.IsOpenApiBuild
    ? new AesGcmFieldProtector(RandomNumberGenerator.GetBytes(AesGcmFieldProtector.KeySizeBytes))
    : DataEncryptionSetup.CreateProtector(builder.Configuration["App:DataEncryptionKey"], builder.Environment.IsDevelopment());
builder.Services.AddSingleton(protector);

// Uploaded files go to a directory outside the web root (a Docker volume at /app/storage); nothing serves it statically.
var storagePath = Path.GetFullPath(builder.Configuration["App:StoragePath"] ?? "storage", builder.Environment.ContentRootPath);
builder.Services.AddSingleton<IFileStorageService>(new LocalFileStorageService(storagePath, protector));

builder.Services.AddResendEmail(ResendSettings.FromConfiguration(builder.Configuration));
builder.Services.AddGotenbergPdfConverter(builder.Configuration);

var app = builder.Build();

if (!AuthSetup.IsOpenApiBuild)
{
    // First, in every environment: an application role that bypasses row-level security stops the start before anything changes (Slice 30).
    await DatabaseRoleSetup.PrepareAsync(app.Configuration);
    await app.Services.InitializeIdentityModuleAsync();
    await app.Services.InitializeHrModuleAsync();
    // After a restore the deleted companies are blocked again before the first request (slice 60).
    await app.Services.ApplyRestoredDeletionsAsync();
    StartupSummary.Write(app);
}

// First in the pipeline: behind Caddy the request must look like https://<DOMAIN> to everything after it
// (OpenIddict issuer, redirect URIs, secure cookies).
app.UseForwardedHeaders();
// Before authentication: a session cookie is checked against the database, which this answer must neither need nor load.
app.UseHealthChecks(HealthSetup.Path);
app.UseAccountPageHeaders();

// Unhandled exceptions and bare error status codes are returned as RFC 7807 ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();

// After forwarded headers: the limiter partitions by the real client address.
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseCoreSuiteTenancy();

app.MapOpenApi();
app.MapControllers();
app.MapRazorPages();

await app.RunAsync();
