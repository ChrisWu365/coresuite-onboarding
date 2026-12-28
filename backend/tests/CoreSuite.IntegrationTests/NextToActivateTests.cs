using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.NextToActivate;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.DashboardSeed;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>"Next candidate to activate" (slice 48, AC-48.11): who is next, how many wait, and who may ask.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class NextToActivateTests(ApiFactory factory)
{
    private const string Url = "/api/admin/candidates/next-to-activate";

    private static Task<NextToActivateResponse> ReadAsync(HrDbContext db) =>
        new NextToActivateHandler(db).HandleAsync(CancellationToken.None);

    /// <summary>A candidate ready for activation; with <paramref name="visaExpiry"/> on a work visa, saved on a day before the expiry.</summary>
    private static Candidate AddReady(HrDbContext db, string name, DateOnly? visaExpiry = null, string? email = null)
    {
        var day = visaExpiry is { } end && end < NzToday() ? end : NzToday();
        var now = new DateTimeOffset(day.AddDays(-2).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var (candidate, _) = Candidate.Create(name, email ?? $"{Guid.NewGuid():N}@example.com", "Cook", now);
        candidate.Fill(now);
        if (visaExpiry is { } expiry)
        {
            candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, expiry, now);
        }

        candidate.Submit(now, hasRightToWorkDocument: true);
        if (candidate.Status == CandidateStatus.PendingReview)
        {
            candidate.AgreementGeneratedAfterReview(now);
        }
        else
        {
            candidate.AgreementGeneratedOnSubmit();
        }

        candidate.SignAgreement();
        candidate.CompleteInduction();
        db.Candidates.Add(candidate);
        return candidate;
    }

    /// <summary>The queue position: with no induction row the last change decides, which the audit interceptor stamps at save time.</summary>
    private static Task<int> WaitingSinceAsync(HrDbContext db, Candidate candidate, int daysAgo) =>
        db.Candidates.Where(row => row.Id == candidate.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.UpdatedAt, DateTimeOffset.UtcNow.AddDays(-daysAgo)));

    [Fact]
    [Trait("AC", "AC-48.11")]
    public async Task The_longest_waiting_is_next_and_expired_visas_are_counted_apart_while_today_is_still_valid()
    {
        var (result, expected) = await factory.InEmptyDatabaseAsync(async db =>
        {
            var newest = AddReady(db, "Newest no visa");
            var expired = AddReady(db, "Expired yesterday", NzToday().AddDays(-1));
            var today = AddReady(db, "Expires today", NzToday());
            var later = AddReady(db, "Valid visa", NzToday().AddYears(1));
            AddCandidate(db, "Not ready", CandidateStatus.ContractSigned, DateTimeOffset.UtcNow.AddDays(-30));
            await db.SaveChangesAsync();
            await WaitingSinceAsync(db, newest, 1);
            await WaitingSinceAsync(db, expired, 20);
            await WaitingSinceAsync(db, today, 10);
            await WaitingSinceAsync(db, later, 5);
            db.ChangeTracker.Clear();
            return (await ReadAsync(db), today.Id);
        });

        Assert.Equal(new NextToActivateResponse(expected, "Expires today", 3, 1), result);
    }

    [Fact]
    [Trait("AC", "AC-48.11")]
    [Trait("AC", "AC-48.13")]
    public async Task With_nobody_ready_or_only_expired_visas_there_is_no_next_candidate()
    {
        var results = await factory.InEmptyDatabaseAsync(async db =>
        {
            AddCandidate(db, "Still to review", CandidateStatus.PendingReview, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            var nobody = await ReadAsync(db);
            AddReady(db, "Lapsed", NzToday().AddDays(-5));
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            return (nobody, lapsed: await ReadAsync(db), views: await db.SensitiveViews.CountAsync());
        });

        Assert.Equal(new NextToActivateResponse(null, null, 0, 0), results.nobody);
        Assert.Equal(new NextToActivateResponse(null, null, 0, 1), results.lapsed);
        Assert.Equal(0, results.views);
    }

    [Fact]
    [Trait("AC", "AC-48.11")]
    public async Task A_candidate_whose_email_now_belongs_to_an_employed_employee_is_not_left_out()
    {
        var (result, expected) = await factory.InEmptyDatabaseAsync(async db =>
        {
            var employee = await AddActiveEmployeeAsync(db, "Already here");
            var clash = AddReady(db, "Same address", email: employee.Email);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            return (await ReadAsync(db), clash.Id);
        });

        Assert.Equal(new NextToActivateResponse(expected, "Same address", 1, 0), result);
    }

    [Fact]
    [Trait("AC", "AC-48.21")]
    public async Task Without_a_session_it_is_401_and_without_either_permission_403()
    {
        using var anonymous = factory.CreateClient();
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var member = await factory.SignInAsync(await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Member), DefaultTenant.Id);

        using var unauthorized = await anonymous.GetAsync(Url);
        using var memberRefused = await member.GetAsync(Url);
        using var noManage = await admin.GetWithoutAsync(Url, PermissionKey.CandidatesManage);
        using var noSensitive = await admin.GetWithoutAsync(Url, PermissionKey.SensitiveDataRead);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberRefused.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noManage.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noSensitive.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-48.11")]
    [Trait("AC", "AC-48.21")]
    public async Task Another_companys_candidates_are_never_counted_or_named()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        await factory.InductedAsync(admin);
        var tenantB = await factory.CreateTenantAsync($"Next {Guid.NewGuid():N}"[..20]);
        using var other = await factory.SignInAsync(await factory.CreateAdminAsync(tenantB), tenantB);

        var mine = await DashboardKit.GetOkAsync<NextToActivateResponse>(admin, Url);
        var theirs = await DashboardKit.GetOkAsync<NextToActivateResponse>(other, Url);

        Assert.True(mine.Ready >= 1);
        Assert.NotNull(mine.CandidateId);
        Assert.Equal(new NextToActivateResponse(null, null, 0, 0), theirs);
    }
}
