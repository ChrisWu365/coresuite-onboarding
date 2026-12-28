using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeImportKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What an import saves, and what it refuses.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeImportRunTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-54.20")]
    public async Task Rows_with_errors_or_nobody_to_import_are_400_under_file_and_save_nothing()
    {
        using var admin = await AdminAsync();
        var good = new ImportPerson { Site = Unique("Never") };
        var bad = Book(good, new ImportPerson { Position = null });
        var known = new ImportPerson();
        await ImportOkAsync(admin, Book(known));

        using var withErrors = await PostImportAsync(admin, bad, (await PreviewOkAsync(admin, bad)).PreviewHash);
        using var nobody = await PostImportAsync(admin, Book(known), (await PreviewOkAsync(admin, Book(known))).PreviewHash);
        using var noHash = await PostImportAsync(admin, Book(good), null);

        Assert.Equal(HttpStatusCode.BadRequest, withErrors.StatusCode);
        Assert.Contains("fix", await ErrorAsync(withErrors, "file"));
        Assert.Equal(HttpStatusCode.BadRequest, nobody.StatusCode);
        Assert.Contains("nobody", await ErrorAsync(nobody, "file"));
        Assert.Equal(HttpStatusCode.BadRequest, noHash.StatusCode);
        Assert.NotNull(await ErrorAsync(noHash, "previewHash"));
        Assert.Equal(0, await factory.EmployeesWithNameAsync(good.Name));
        Assert.False(await factory.QueryAsync(db => db.Sites.AnyAsync(site => site.Name == good.Site)));
    }

    [Fact]
    [Trait("AC", "AC-54.21"), Trait("AC", "AC-54.25"), Trait("AC", "AC-54.27"), Trait("AC", "AC-54.30")]
    public async Task The_imported_people_are_active_with_their_history_encrypted_and_nothing_is_sent_or_assigned()
    {
        using var admin = await AdminAsync();
        await HsDocumentKit.CreateHsOkAsync(admin);
        var site = Unique("Quay");
        var person = new ImportPerson
        {
            Phone = "021 444 5555",
            Born = "1990-11-02",
            Address = "9 Secret Lane",
            ContactName = "Sam Secret",
            ContactPhone = "027 444 6666",
            Relationship = "Partner",
            Site = site,
        };
        var other = new ImportPerson();
        await factory.DrainOutboxAsync();
        var mails = factory.EmailSender.Sent.Count;
        var jobs = await factory.QueryAsync(db => db.EmailOutbox.CountAsync());

        var result = await ImportOkAsync(admin, Book(person, other));

        Assert.Equal((2, 0), (result.Imported, result.Skipped));
        Assert.Equal([site], result.SitesCreated);
        var employee = await factory.ImportedAsync(person);
        Assert.Equal((LifecycleStatus.Active, (Guid?)null), (employee.LifecycleStatus, employee.CandidateId));
        Assert.Equal(
            (person.Email, "Cleaner", new DateOnly(2024, 5, 13), "021 444 5555", new DateOnly(1990, 11, 2), "9 Secret Lane", "Sam Secret", "027 444 6666", "Partner"),
            (employee.Email, employee.PositionTitle, employee.StartDate!.Value, employee.Phone, employee.DateOfBirth!.Value, employee.Address,
                employee.EmergencyContactName, employee.EmergencyContactPhone, employee.EmergencyContactRelationship));
        var history = await factory.EmployeeAuditAllAsync(employee.Id);
        Assert.Equal([EmployeeAuditActions.Imported, EmployeeAuditActions.SiteAssigned], history.Select(log => log.Action));
        Assert.Equal(
            ("OnboardingInProgress", "Active", Employee.ImportOverrideReason),
            (history[0].FromStatus, history[0].ToStatus, history[0].Reason));
        Assert.Equal(site, history[1].Reason);
        Assert.True(history[0].OccurredAt < history[1].OccurredAt);
        Assert.NotEqual(AuditLog.CandidateActor, history[0].Actor);
        Assert.Equal(jobs, await factory.QueryAsync(db => db.EmailOutbox.CountAsync()));
        await factory.DrainOutboxAsync();
        Assert.Equal(mails, factory.EmailSender.Sent.Count);
        Assert.Equal(0, await factory.QueryAsync(db => db.HsAcknowledgements.CountAsync(row => row.EmployeeId == employee.Id)));

        var raw = await factory.QueryAsync(db => db.Database.SqlQuery<string>(
            $"SELECT concat_ws('|', e.email, e.phone, e.date_of_birth, e.address, e.emergency_contact_name, e.emergency_contact_phone, e.emergency_contact_relationship) AS \"Value\" FROM hr.employees e WHERE e.id = {employee.Id}")
            .SingleAsync());
        Assert.All(
            new[] { person.Email!, "021 444 5555", "1990-11-02", "Secret", "027 444 6666", "Partner" },
            value => Assert.DoesNotContain(value, raw, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("AC", "AC-54.26")]
    public async Task The_detail_of_an_imported_employee_has_no_candidate_payroll_or_right_to_work()
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson();
        await ImportOkAsync(admin, Book(person));

        var detail = await GetDetailAsync(admin, (await factory.ImportedAsync(person)).Id);

        Assert.Null(detail.CandidateId);
        Assert.Null(detail.RehireOf);
        // Nothing on record is answered as no payroll block at all.
        Assert.Null(detail.Payroll);
    }
}
