using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

builder.Services.AddIdentityModule();
builder.Services.AddHrModule();

var app = builder.Build();

// Unhandled exceptions and bare error status codes are returned as RFC 7807 ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
app.MapHealthChecks("/api/health");
app.MapControllers();

await app.RunAsync();

public partial class Program;
