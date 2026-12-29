using System.Net;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeImportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The import waits for the other requests it has to, and two of them never create a person twice (AC-54.23).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce), Trait("AC", "AC-54.23")]
public class EmployeeImportLockTests(ApiFactory factory)
{
    private static readonly TimeSpan Held = TimeSpan.FromSeconds(2);

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<HttpResponseMessage> SendWhileAdvisoryHeldAsync(string key, Func<Task<HttpResponseMessage>> send)
    {
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, key);
        var request = send();
        await BlockedRequest.WaitAsync(request, Held);
        var finished = request.IsCompleted;
        await held.ReleaseAsync();
        var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.False(finished, "The import finished while another transaction held the lock.");
        return response;
    }

    [Theory]
    [InlineData("import")]
    [InlineData("email")]
    public async Task The_import_waits_for_the_company_import_lock_and_for_the_email_lock(string which)
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson();
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;
        var key = which == "import" ? $"{DefaultTenant.Id}:employee-import" : $"{DefaultTenant.Id}:{person.Email}";

        using var response = await SendWhileAdvisoryHeldAsync(key, () => PostImportAsync(admin, file, hash));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // NO KEY UPDATE, not UPDATE: the foreign key of a new assignment would wait for UPDATE even without the handler's lock.
    [Fact]
    public async Task A_deactivation_under_way_is_waited_for_and_then_refused_with_409()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var person = new ImportPerson { Site = site.Name };
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                (await db.Sites.SingleAsync(row => row.Id == site.Id)).Deactivate();
                await db.SaveChangesAsync();
            },
            () => PostImportAsync(admin, file, hash));

        await AssertChangedAsync(response);
        Assert.Equal(0, await factory.EmployeesWithNameAsync(person.Name));
    }

    // A preview saves nothing, so it has nothing to protect and waits for nobody.
    [Fact]
    [Trait("AC", "AC-54.19")]
    public async Task A_preview_answers_while_another_transaction_holds_the_site_for_update()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var file = Book(new ImportPerson { Site = site.Name });
        await using var held = await HeldLocks.TakeAsync(factory.OwnerConnectionString, $"id = '{site.Id}'", ["sites"]);

        var request = PreviewOkAsync(admin, file);
        await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(8));
        var answered = request.IsCompleted;
        await held.ReleaseAsync();
        var preview = await request;

        Assert.True(answered, "The preview waited for the lock on the site.");
        Assert.Equal((1, 0), (preview.ToImport, preview.WithErrors));
    }

    // A rename commits while the import waits for its first site lock, so the name now means another site, which is not locked
    // yet. It has to be locked and read again, or its deactivation at the same moment goes unseen.
    [Fact]
    [Trait("AC", "AC-54.16")]
    public async Task A_site_that_takes_the_name_while_the_import_waits_is_locked_too()
    {
        using var admin = await AdminAsync();
        var (wanted, other) = (await admin.NewSiteAsync(), await admin.NewSiteAsync());
        var person = new ImportPerson { Site = wanted.Name };
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;
        await using var rename = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString,
            $"UPDATE hr.sites SET name = '{Unique("Old")}' WHERE id = '{wanted.Id}'; UPDATE hr.sites SET name = '{wanted.Name}' WHERE id = '{other.Id}'");
        // Queued on the row of the other site, so it holds that row as soon as the rename commits.
        var queued = HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"SELECT 1 FROM hr.sites WHERE id = '{other.Id}' FOR NO KEY UPDATE");
        await BlockedRequest.WaitAsync(queued, Held);
        var request = PostImportAsync(admin, file, hash);
        await BlockedRequest.WaitAsync(request, Held);

        await rename.ReleaseAsync();
        await using var deactivation = await queued.WaitAsync(TimeSpan.FromSeconds(30));
        await BlockedRequest.WaitAsync(request, Held);
        var finished = request.IsCompleted;
        await deactivation.RunAsync($"UPDATE hr.sites SET is_active = false WHERE id = '{other.Id}'");
        await deactivation.ReleaseAsync();
        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.False(finished, "The import did not wait for the site that had taken the name.");
        await AssertChangedAsync(response);
        Assert.Equal(0, await factory.EmployeesWithNameAsync(person.Name));
    }

    [Fact]
    public async Task Two_imports_of_one_file_at_the_same_moment_create_the_person_once()
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson { Site = Unique("Race") };
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;

        var responses = await Task.WhenAll(PostImportAsync(admin, file, hash), PostImportAsync(admin, file, hash));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
        Assert.Equal(1, await factory.EmployeesWithNameAsync(person.Name));
    }

    [Fact]
    public async Task A_lock_held_too_long_is_503_database_busy_and_saves_nothing()
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson();
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, $"{DefaultTenant.Id}:employee-import");
        factory.Timeouts.LockTimeout = "1s";
        try
        {
            using var response = await PostImportAsync(admin, file, hash);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("database_busy", await ProblemTestKit.ReasonOrNullAsync(response));
        }
        finally
        {
            factory.Timeouts.LockTimeout = null;
        }

        Assert.Equal(0, await factory.EmployeesWithNameAsync(person.Name));
    }

    // A site created by hand at the same moment: the lookup did not see it, the unique index does, and the answer is the same 409.
    [Fact]
    [Trait("AC", "AC-54.22")]
    public async Task A_site_created_by_hand_at_the_same_moment_is_409()
    {
        using var admin = await AdminAsync();
        var name = Unique("Hand");
        var person = new ImportPerson { Site = name };
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                db.Sites.Add(new CoreSuite.Modules.Hr.Sites.Site(name, null));
                await db.SaveChangesAsync();
            },
            () => PostImportAsync(admin, file, hash));

        await AssertChangedAsync(response);
        Assert.Equal(0, await factory.EmployeesWithNameAsync(person.Name));
    }
}
