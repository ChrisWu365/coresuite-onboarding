using System.Security.Claims;
using CoreSuite.Modules.Hr;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AuditInterceptorTests(ApiFactory factory)
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task Insert_stamps_creation_and_update_with_the_token_subject_in_utc()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        SignIn(scope, "user-1");
        var before = DateTimeOffset.UtcNow;

        var document = DocumentStorageTests.NewDocument(LocalFileStorageService.GenerateKey(before));
        db.Documents.Add(document);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var saved = await db.Documents.SingleAsync(row => row.Id == document.Id);
        Assert.Equal("user-1", saved.CreatedBy);
        Assert.Equal("user-1", saved.UpdatedBy);
        Assert.Equal(TimeSpan.Zero, saved.CreatedAt.Offset);
        Assert.InRange(saved.CreatedAt, before - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);
        Assert.Equal(saved.CreatedAt, saved.UpdatedAt);
    }

    [Fact]
    public async Task Update_restamps_the_update_columns_and_never_the_creation_columns()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        SignIn(scope, "creator");
        var document = DocumentStorageTests.NewDocument(LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow));
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        var createdAt = document.CreatedAt;

        SignIn(scope, "editor");
        db.Entry(document).Property(row => row.OriginalFileName).CurrentValue = "renamed.txt";
        // A handler that tampers with the creation stamp must not get it into the database.
        document.CreatedBy = "forged";
        document.CreatedAt = createdAt.AddYears(-1);
        // Synchronous on purpose: the interceptor must stamp on both save paths.
        db.SaveChanges();

        Assert.Equal("creator", document.CreatedBy);
        Assert.Equal(createdAt, document.CreatedAt);

        db.ChangeTracker.Clear();
        var saved = await db.Documents.SingleAsync(row => row.Id == document.Id);
        Assert.Equal("renamed.txt", saved.OriginalFileName);
        Assert.Equal("creator", saved.CreatedBy);
        Assert.Equal("editor", saved.UpdatedBy);
        Assert.InRange(saved.CreatedAt, createdAt - ClockTolerance, createdAt + ClockTolerance);
        Assert.True(saved.UpdatedAt >= saved.CreatedAt);
    }

    [Fact]
    public async Task Without_a_current_user_the_timestamps_are_set_and_the_user_columns_stay_null()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();

        var document = DocumentStorageTests.NewDocument(LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow));
        db.Documents.Add(document);
        await db.SaveChangesAsync();

        Assert.Null(document.CreatedBy);
        Assert.Null(document.UpdatedBy);
        Assert.NotEqual(default, document.CreatedAt);
        Assert.NotEqual(default, document.UpdatedAt);
    }

    [Fact]
    public async Task Saving_without_changes_leaves_the_audit_columns_alone()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        var document = DocumentStorageTests.NewDocument(LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow));
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        var updatedAt = document.UpdatedAt;

        SignIn(scope, "someone-else");
        await db.SaveChangesAsync();

        Assert.Equal(updatedAt, document.UpdatedAt);
        Assert.Null(document.UpdatedBy);
    }

    /// <summary>Makes the scope look like a request carrying a token with the given <c>sub</c>.</summary>
    private static void SignIn(AsyncServiceScope scope, string subject)
    {
        var identity = new ClaimsIdentity([new Claim("sub", subject)], authenticationType: "Test");
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
    }
}
