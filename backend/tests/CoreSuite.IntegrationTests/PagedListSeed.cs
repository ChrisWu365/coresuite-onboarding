using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.IntegrationTests;

/// <summary>An employee to seed. Its status is reached through the entities.</summary>
internal sealed record Person(
    string Name,
    LifecycleStatus Status = LifecycleStatus.Active,
    string Position = "Cook",
    string? Email = null,
    DateOnly? StartDate = null,
    DateOnly? VisaExpiry = null,
    DateOnly? LastDay = null);

/// <summary>Seeds people for the list tests in batches, through the entities.</summary>
internal static class PagedListSeed
{
    public static async Task<List<Employee>> AddPeopleAsync(HrDbContext db, IReadOnlyList<Person> people)
    {
        var today = EmployeeSiteKit.NzToday();
        var candidates = new List<(Person Person, Candidate Candidate, DateOnly Day)>();
        foreach (var person in people)
        {
            // A lapsed visa is only accepted when the details are saved before the expiry and activated on that day.
            var day = person.VisaExpiry ?? today;
            var now = new DateTimeOffset(day.AddDays(-2).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
            var (candidate, _) = Candidate.Create(
                person.Name, person.Email ?? $"{Guid.NewGuid():N}@example.com", person.Position, now, startDate: person.StartDate);
            candidate.Fill(now);
            if (person.VisaExpiry is { } expiry)
            {
                candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, expiry, now);
            }

            candidate.Submit(now, hasRightToWorkDocument: true);
            DashboardSeed.GenerateAgreement(candidate, now);
            candidate.SignAgreement();
            candidate.CompleteInduction();
            db.Candidates.Add(candidate);
            candidates.Add((person, candidate, day));
        }

        // The candidate rows exist before the employees: each holds a foreign key to the other.
        await db.SaveChangesAsync();
        var employees = new List<Employee>();
        foreach (var (person, candidate, day) in candidates)
        {
            var employee = person.Status == LifecycleStatus.OnboardingInProgress
                ? Employee.Create(
                    candidate.Id, candidate.FullName, candidate.Email, candidate.PositionTitle,
                    new EmployeeProfile(null, null, null, null, null, null, person.StartDate))
                : candidate.Activate(day);
            if (person.Status is LifecycleStatus.OffboardingInProgress or LifecycleStatus.Inactive)
            {
                employee.StartOffboarding(person.LastDay ?? today.AddDays(30), null, today);
            }

            if (person.Status == LifecycleStatus.Inactive)
            {
                employee.CompleteOffboarding();
            }

            db.Employees.Add(employee);
            employees.Add(employee);
        }

        await db.SaveChangesAsync();
        return employees;
    }

    /// <summary>A candidate in <paramref name="status"/> (not <c>Active</c>: seed an employee for that).</summary>
    public static Candidate AddApplicant(
        HrDbContext db, string name, CandidateStatus status, bool expired = false, string position = "Cook", string? email = null)
    {
        var now = DateTimeOffset.UtcNow.AddDays(expired ? -8 : 0);
        var review = status is CandidateStatus.PendingReview or CandidateStatus.Closed;
        var (candidate, _) = Candidate.Create(
            name, email ?? $"{Guid.NewGuid():N}@example.com", position, now, requireReviewBeforeContract: review);
        if (status != CandidateStatus.Invited)
        {
            candidate.FillAndSubmit(now);
            if (status is CandidateStatus.ContractReady or CandidateStatus.ContractSigned or CandidateStatus.ReadyForActivation)
            {
                DashboardSeed.GenerateAgreement(candidate, now);
            }

            if (status is CandidateStatus.ContractSigned or CandidateStatus.ReadyForActivation)
            {
                candidate.SignAgreement();
            }

            if (status == CandidateStatus.ReadyForActivation)
            {
                candidate.CompleteInduction();
            }

            if (status == CandidateStatus.Closed)
            {
                candidate.Close("Not suitable.");
            }
        }

        db.Candidates.Add(candidate);
        return candidate;
    }
}
