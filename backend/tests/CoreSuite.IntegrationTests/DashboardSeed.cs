using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Sites;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Builds dashboard data through the entities in an empty database, with the timestamps the test chooses. Nothing here
/// writes a status directly: every row reaches its status through its state machine.
/// </summary>
internal static class DashboardSeed
{
    /// <summary>A candidate in <paramref name="status"/> whose link was issued at <paramref name="createdAt"/> (the link lives seven days).</summary>
    public static Candidate AddCandidate(
        HrDbContext db, string name, CandidateStatus status, DateTimeOffset createdAt, DateTimeOffset? submittedAt = null, DateOnly? startDate = null)
    {
        var review = status is CandidateStatus.PendingReview or CandidateStatus.Rejected;
        var (candidate, _) = Candidate.Create(
            name, $"{Guid.NewGuid():N}@example.com", "Cook", createdAt, startDate: startDate, requireReviewBeforeContract: review);
        if (status != CandidateStatus.Invited)
        {
            var at = submittedAt ?? createdAt;
            candidate.FillAndSubmit(at);
            if (status is CandidateStatus.ContractReady or CandidateStatus.ContractSigned or CandidateStatus.ReadyForActivation)
            {
                GenerateAgreement(candidate, at);
            }

            if (status is CandidateStatus.ContractSigned or CandidateStatus.ReadyForActivation)
            {
                candidate.SignAgreement();
            }

            if (status == CandidateStatus.ReadyForActivation)
            {
                candidate.CompleteInduction();
            }

            if (status == CandidateStatus.Rejected)
            {
                candidate.Reject("Not suitable.");
            }
        }

        db.Candidates.Add(candidate);
        return candidate;
    }

    /// <summary>
    /// An <c>Active</c> employee made the real way (a candidate activated). A visa expiry before today is stored by saving the
    /// candidate's details on a day before the expiry and activating on the expiry day, the only way the entity accepts it.
    /// </summary>
    public static async Task<Employee> AddActiveEmployeeAsync(HrDbContext db, string name, DateOnly? visaExpiry = null)
    {
        var day = visaExpiry ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var now = new DateTimeOffset(day.AddDays(-2).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var (candidate, _) = Candidate.Create(name, $"{Guid.NewGuid():N}@example.com", "Cook", now);
        candidate.Fill(now);
        if (visaExpiry is { } expiry)
        {
            candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, expiry, now);
        }

        candidate.Submit(now, hasRightToWorkDocument: true);
        GenerateAgreement(candidate, now);
        candidate.SignAgreement();
        candidate.CompleteInduction();
        // The candidate row exists before the employee: each holds a foreign key to the other, as in the activation request.
        db.Candidates.Add(candidate);
        await db.SaveChangesAsync();
        var employee = candidate.Activate(day);
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee;
    }

    /// <summary>The agreement step after a submission: a candidate without a start date or pay rate waits for review first, as in the portal.</summary>
    private static void GenerateAgreement(Candidate candidate, DateTimeOffset now)
    {
        if (candidate.Status == CandidateStatus.PendingReview)
        {
            candidate.AgreementGeneratedAfterReview(now);
        }
        else
        {
            candidate.AgreementGeneratedOnSubmit();
        }
    }

    public static async Task<Employee> AddOffboardingEmployeeAsync(HrDbContext db, string name, DateOnly lastDay, DateOnly? visaExpiry = null)
    {
        var employee = await AddActiveEmployeeAsync(db, name, visaExpiry);
        employee.StartOffboarding(lastDay, null, EmployeeSiteKit.NzToday());
        await db.SaveChangesAsync();
        return employee;
    }

    public static Site AddSite(HrDbContext db, string name, bool active = true)
    {
        var site = new Site(name, null);
        if (!active)
        {
            site.Deactivate();
        }

        db.Sites.Add(site);
        return site;
    }

    public static void Assign(HrDbContext db, Employee employee, Site site) =>
        db.EmployeeSites.Add(EmployeeSite.Create(employee.Id, site, null, new DateOnly(2025, 3, 1)));

    /// <summary>A <c>Failed</c> email job for the employee, reached through the machine (five failed attempts).</summary>
    public static EmailOutboxItem AddFailedEmail(HrDbContext db, Guid employeeId, DateTimeOffset createdAt)
    {
        var job = EmailOutboxItem.Create(EmailOutboxKind.HsLink, employeeId, createdAt);
        for (var attempt = 0; attempt < EmailOutboxItem.MaxAttempts; attempt++)
        {
            job.AttemptFailed("ResendException", createdAt);
        }

        db.EmailOutbox.Add(job);
        return job;
    }

    /// <summary>An employment contract for the employee, sent at <paramref name="sentAt"/> (a past <paramref name="expiresOn"/> makes it lapsed).</summary>
    public static async Task<Contract> AddSentContractAsync(HrDbContext db, Employee employee, DateTimeOffset sentAt, DateOnly? expiresOn = null)
    {
        var document = Document.ForEmployee(
            employee.Id, DocumentTypeIds.EmploymentContracts, "contract.pdf", "application/pdf", 1, $"contract-{Guid.NewGuid():N}");
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        var contract = Contract.Create(employee.Id, "Employment agreement", document.Id);
        contract.Send(sentAt, expiresOn);
        db.Contracts.Add(contract);
        return contract;
    }

    /// <summary>A published H&amp;S document at version 1.</summary>
    public static async Task<HsDocument> AddHsDocumentAsync(HrDbContext db, string title)
    {
        var (document, version) = HsDocument.Create(title, null, false, await AddHsFileAsync(db), null, HsSourceFormat.Pdf, DateTimeOffset.UtcNow);
        db.HsDocuments.Add(document);
        db.HsDocumentVersions.Add(version);
        return document;
    }

    /// <summary>Publishes the next version of the document.</summary>
    public static async Task PublishHsVersionAsync(HrDbContext db, HsDocument document) =>
        db.HsDocumentVersions.Add(document.PublishVersion(await AddHsFileAsync(db), null, HsSourceFormat.Pdf, DateTimeOffset.UtcNow));

    /// <summary>A <c>Pending</c> acknowledgement of the document's version, assigned at <paramref name="assignedAt"/>.</summary>
    public static void AddHsPending(HrDbContext db, Employee employee, HsDocument document, int version, DateTimeOffset assignedAt) =>
        db.HsAcknowledgements.Add(HsAcknowledgement.Create(employee.Id, document.Id, version, assignedAt));

    private static async Task<Guid> AddHsFileAsync(HrDbContext db)
    {
        var file = Document.ForHsDocument("hs.pdf", "application/pdf", 1, $"hs-{Guid.NewGuid():N}");
        db.Documents.Add(file);
        await db.SaveChangesAsync();
        return file.Id;
    }
}
