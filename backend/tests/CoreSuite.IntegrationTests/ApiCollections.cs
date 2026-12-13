namespace CoreSuite.IntegrationTests;

// The suite runs as three xUnit collections. Collections run in parallel, each with its own ApiFactory and so its own PostgreSQL
// container, database, storage folder and fakes. Tests inside one collection run serially and share that database, so a test may
// rely on the single-writer assumptions it always had; it never sees another collection's data. Pick the collection by area, and
// keep the three at roughly equal total time (about 5.5 min each at the 2026-12-13 baseline).

/// <summary>Candidate invitation, portal and onboarding, agreements and inductions, contracts and templates, document files, public rate limits.</summary>
[CollectionDefinition(Name)]
public sealed class OnboardingApiDefinition : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api: onboarding";
}

/// <summary>Employees (read, update, email, encryption, uploads, eligibility) and sites with their assignments.</summary>
[CollectionDefinition(Name)]
public sealed class WorkforceApiDefinition : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api: workforce";
}

/// <summary>Health and safety documents, email outbox and templates, dashboard, offboarding, and platform concerns (identity, errors, observability, migrations).</summary>
[CollectionDefinition(Name)]
public sealed class ComplianceApiDefinition : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api: compliance and platform";
}

/// <summary>Names for <c>[Collection]</c>, so a typo cannot silently create a fourth collection with a fourth container.</summary>
public static class ApiCollections
{
    public const string Onboarding = OnboardingApiDefinition.Name;

    public const string Workforce = WorkforceApiDefinition.Name;

    public const string Compliance = ComplianceApiDefinition.Name;
}
