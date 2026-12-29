using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.Modules.Hr.Features.Dashboard.Setup;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeImportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The task for workers never assigned a mandatory H&amp;S document, and set-up step 4.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeImportTaskTests(ApiFactory factory)
{
    private static readonly HsQuiz Quiz = HsQuiz.Create(
        Enumerable.Range(1, 3).Select(number => new HsQuizQuestion($"Question {number}?", ["Yes", "No"], 0)).ToList()).Value;

    private static Employee Worker(string name)
    {
        var profile = new EmployeeProfile(null, null, null, null, null, null, new DateOnly(2024, 1, 1));
        return Employee.Import(name, $"{Guid.NewGuid():N}@example.com", "Cleaner", profile, new DateOnly(2026, 1, 1));
    }

    private static async Task<HsDocument> AddDocumentAsync(HrDbContext db, bool mandatory = true, bool active = true)
    {
        var file = Document.ForHsDocument("hs.pdf", "application/pdf", 1, $"hs-{Guid.NewGuid():N}");
        db.Documents.Add(file);
        await db.SaveChangesAsync();
        var (document, version) = HsDocument.Create($"Hs {Guid.NewGuid():N}", null, mandatory, file.Id, Quiz, HsSourceFormat.Pdf, DateTimeOffset.UtcNow);
        if (!active)
        {
            document.Deactivate();
        }

        db.HsDocuments.Add(document);
        db.HsDocumentVersions.Add(version);
        await db.SaveChangesAsync();
        return document;
    }

    private static async Task PublishAsync(HrDbContext db, HsDocument document)
    {
        var file = Document.ForHsDocument("hs.pdf", "application/pdf", 1, $"hs-{Guid.NewGuid():N}");
        db.Documents.Add(file);
        await db.SaveChangesAsync();
        db.HsDocumentVersions.Add(document.PublishVersion(file.Id, Quiz, HsSourceFormat.Pdf, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }

    private static async Task<DashboardTask?> TaskAsync(HrDbContext db, ICurrentMember? member = null) =>
        (await new DashboardOverviewHandler(db, member ?? FakeMember.All).HandleAsync(CancellationToken.None))
        .Compliance.SingleOrDefault(task => task.Kind == DashboardTaskKind.HsMissing);

    [Fact]
    [Trait("AC", "AC-54.33")]
    public async Task The_task_counts_each_active_worker_without_a_row_for_some_active_mandatory_document()
    {
        await factory.InEmptyDatabaseAsync(async db =>
        {
            var covered = Worker("Covered");
            var partly = Worker("Partly");
            var never = Worker("Never");
            var acknowledged = Worker("Acknowledged");
            var outdated = Worker("Outdated");
            var leaving = Worker("Leaving");
            var left = Worker("Left");
            var today = new DateOnly(2026, 1, 1);
            leaving.StartOffboarding(today, null, today);
            left.StartOffboarding(today, null, today);
            left.CompleteOffboarding();
            foreach (var worker in new[] { partly, never, covered, acknowledged, outdated, leaving, left })
            {
                db.Employees.Add(worker);
                await db.SaveChangesAsync();
            }
            await AddDocumentAsync(db, mandatory: false);
            await AddDocumentAsync(db, active: false);
            var noMandatory = await TaskAsync(db);
            var first = await AddDocumentAsync(db);
            var second = await AddDocumentAsync(db);
            await PublishAsync(db, first);
            await PublishAsync(db, second);
            var read = new[] { first, second }.Select(document => HsAcknowledgement.Create(acknowledged.Id, document.Id, 2, DateTimeOffset.UtcNow)).ToList();
            read.ForEach(row => row.Acknowledge(DateTimeOffset.UtcNow));
            db.HsAcknowledgements.AddRange(read);
            db.HsAcknowledgements.AddRange(
                HsAcknowledgement.Create(covered.Id, first.Id, 2, DateTimeOffset.UtcNow),
                HsAcknowledgement.Create(covered.Id, second.Id, 2, DateTimeOffset.UtcNow),
                HsAcknowledgement.Create(outdated.Id, first.Id, 1, DateTimeOffset.UtcNow),
                HsAcknowledgement.Create(outdated.Id, second.Id, 1, DateTimeOffset.UtcNow),
                HsAcknowledgement.Create(partly.Id, first.Id, 2, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();

            var tasks = (await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None)).Compliance;
            var missing = tasks.Single(task => task.Kind == DashboardTaskKind.HsMissing);
            var listed = (await new ListEmployeesHandler(db, FakeMember.All, Protector()).HandleAsync(
                new EmployeeListQuery { Task = EmployeeTask.HsMissing }, CancellationToken.None)).Value;

            Assert.Null(noMandatory);
            Assert.Equal((false, 2, (Guid?)null), (missing.Overdue, missing.Count, missing.SubjectId));
            Assert.Equal(["Partly", "Never"], missing.Names);
            Assert.Equal(partly.CreatedAt, missing.Since!.Value, TimeSpan.FromMilliseconds(1));
            Assert.Equal(
                tasks.ToList().FindIndex(task => task.Kind == DashboardTaskKind.HsOutstanding) + 1,
                tasks.ToList().FindIndex(task => task.Kind == DashboardTaskKind.HsMissing));
            Assert.Equal(new[] { partly.Id, never.Id }.Order(), listed.Items.Select(item => item.Id).Order());
            Assert.Null(await TaskAsync(db, FakeMember.AllExcept(PermissionKey.HsRead)));
            return 0;
        });
    }

    private IFieldProtector Protector() => factory.Services.GetRequiredService<IFieldProtector>();

    [Fact]
    [Trait("AC", "AC-54.33")]
    public async Task The_list_filter_needs_hs_read_and_holds_an_imported_worker()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        await HsDocumentKit.CreateHsOkAsync(admin);
        var person = new ImportPerson();
        await ImportOkAsync(admin, Book(person));
        var url = $"{EmployeeTestKit.EmployeesUrl}?task=HsMissing&search={person.Name![7..]}";

        using var allowed = await admin.GetAsync(url);
        using var refused = await admin.GetWithoutAsync(url, PermissionKey.HsRead);

        Assert.Contains(person.Name, await allowed.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-54.34")]
    public async Task Step_4_is_done_with_an_employee_only_for_a_member_who_may_read_employees()
    {
        var (empty, all, blind) = await factory.InEmptyDatabaseAsync(async db =>
        {
            var before = await new SetupStatusHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
            db.Employees.Add(Worker("First"));
            await db.SaveChangesAsync();
            return (before,
                await new SetupStatusHandler(db, FakeMember.All).HandleAsync(CancellationToken.None),
                await new SetupStatusHandler(db, FakeMember.AllExcept(PermissionKey.EmployeesRead)).HandleAsync(CancellationToken.None));
        });

        Assert.Equal((false, true, false), (empty.FirstCandidate!.Value, all.FirstCandidate!.Value, blind.FirstCandidate!.Value));
    }
}
