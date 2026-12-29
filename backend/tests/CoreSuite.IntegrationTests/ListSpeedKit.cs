using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>A company of a given size for the speed test of the lists.</summary>
internal static class ListSpeedKit
{
    /// <summary>A current employee whose email address the speed test searches for.</summary>
    public sealed record Company(string Email, Guid SiteId);

    private static readonly CandidateStatus[] Applicants =
    [
        CandidateStatus.Invited, CandidateStatus.DetailsSubmitted, CandidateStatus.PendingReview, CandidateStatus.ContractReady,
        CandidateStatus.ContractSigned, CandidateStatus.ReadyForActivation, CandidateStatus.Closed,
    ];

    /// <summary>
    /// <paramref name="current"/> current and <paramref name="former"/> former employees, each with the candidate they came
    /// from, and <paramref name="applicants"/> further candidates, with people for every dashboard task.
    /// </summary>
    public static Task<Company> SeedCompanyAsync(this ApiFactory factory, string tenant, int current, int former, int applicants) =>
        factory.InTenantAsync(tenant, async db =>
        {
            var today = EmployeeSiteKit.NzToday();
            var email = $"speed-{Guid.NewGuid():N}@example.com";
            var people = new List<Person>();
            for (var index = 0; index < current; index++)
            {
                var start = new DateOnly(2025, 1, 1).AddDays(index % 400);
                if (index % 20 == 5)
                {
                    // Imported below: without a candidate and without a recorded right to work (slice 56).
                    continue;
                }

                people.Add((index % 20) switch
                {
                    0 => new($"Onboarding {index:D4}", LifecycleStatus.OnboardingInProgress, StartDate: start),
                    1 => new($"Passed {index:D4}", LifecycleStatus.OffboardingInProgress, LastDay: today.AddDays(-3)),
                    2 => new($"Lapsed {index:D4}", VisaExpiry: today.AddDays(-5)),
                    3 => new($"Mail {index:D4}", Email: index == 3 ? email : null),
                    4 => new($"Expiring {index:D4}", VisaExpiry: today.AddDays(20)),
                    _ => new($"Worker {index:D4}", StartDate: start),
                });
            }

            people.AddRange(Enumerable.Range(0, former).Select(index => new Person($"Former {index:D4}", LifecycleStatus.Inactive)));
            var employees = await PagedListSeed.AddPeopleAsync(db, people);
            for (var index = 0; index < applicants; index++)
            {
                PagedListSeed.AddApplicant(db, $"Applicant {index:D4}", Applicants[index % Applicants.Length], expired: index % 5 == 0);
            }

            for (var index = 5; index < current; index += 20)
            {
                db.Employees.Add(Modules.Hr.Employees.Employee.Import(
                    $"Imported {index:D4}", $"speed-{Guid.NewGuid():N}@example.com", "Cook",
                    new Modules.Hr.Employees.EmployeeProfile(null, null, null, null, null, null, new DateOnly(2025, 1, 1)), today));
                // Keeps the company's candidate count: everyone seeded from a candidate has one, an imported person does not.
                PagedListSeed.AddApplicant(db, $"Extra {index:D4}", Applicants[index % Applicants.Length], expired: false);
            }

            var site = AddSite(db, "Yard");
            await db.SaveChangesAsync();
            var active = employees.Where(row => row.LifecycleStatus == LifecycleStatus.Active).ToList();
            foreach (var employee in active.Take(active.Count / 2 + 1))
            {
                Assign(db, employee, site);
            }

            var document = await AddHsDocumentAsync(db, "Speed induction");
            await db.SaveChangesAsync();
            foreach (var employee in active.Take(active.Count / 4 + 1))
            {
                AddHsPending(db, employee, document, 1, DateTimeOffset.UtcNow);
            }

            foreach (var employee in active.TakeLast(Math.Min(10, active.Count)))
            {
                await AddSentContractAsync(db, employee, DateTimeOffset.UtcNow);
            }

            await db.SaveChangesAsync();
            return new Company(email, site.Id);
        });
}
