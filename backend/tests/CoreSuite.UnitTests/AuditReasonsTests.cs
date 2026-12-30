using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.UnitTests;

/// <summary>AC-63.7: which history texts are personal (encrypted) and which are fixed (readable).</summary>
public class AuditReasonsTests
{
    private static readonly string[] Retired = ["Rejected", "ConvertedToEmployee", "ReviewStarted"];

    /// <summary>Every constant of every <c>*AuditActions</c> class, so a new one fails the test until it is sorted.</summary>
    private static List<string> Actions() =>
    [
        .. typeof(CandidateAuditActions).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("AuditActions", StringComparison.Ordinal))
            .SelectMany(type => type.GetFields().Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!))
            .Distinct(),
    ];

    [Fact]
    [Trait("AC", "AC-63.7")]
    public void Every_audit_action_is_sorted_as_exactly_one_of_fixed_or_personal()
    {
        var actions = Actions();

        Assert.True(actions.Count > 40, $"Only {actions.Count} actions found.");
        Assert.All(actions.Concat(Retired), action => Assert.True(
            AuditReasons.Personal.Contains(action) ^ AuditReasons.Fixed.Contains(action), $"Sort {action} in AuditReasons: fixed or personal."));
        // Nothing is listed that no code writes or wrote.
        Assert.Empty(AuditReasons.Personal.Concat(AuditReasons.Fixed).Except(actions.Concat(Retired)));
        Assert.Equal(
            ["Approved", "ChangesRequested", "Closed", "EmployeeActivated", "Rejected"], AuditReasons.Personal.Order(StringComparer.Ordinal));
    }

    [Theory]
    [Trait("AC", "AC-63.7")]
    [InlineData("ChangesRequested", true)]
    [InlineData("Closed", true)]
    [InlineData("Approved", true)]
    [InlineData("SomethingNobodySorted", true)]
    [InlineData("SiteAssigned", false)]
    [InlineData("StepSaved", false)]
    public void A_text_goes_to_the_side_its_action_says_and_an_unknown_action_is_personal(string action, bool personal)
    {
        var log = new AuditLog(AuditLog.CandidateEntity, Guid.NewGuid(), action, null, null, "text", "actor", DateTimeOffset.UtcNow);

        Assert.Equal(personal, AuditReasons.IsPersonal(action));
        Assert.Equal("text", log.Reason);
        Assert.Equal(personal ? (null, "text") : ("text", null), (Read(log, "FixedReason"), Read(log, "PersonalReason")));
    }

    private static string? Read(AuditLog log, string name) =>
        (string?)typeof(AuditLog).GetProperty(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(log);

    [Fact]
    [Trait("AC", "AC-63.7")]
    public async Task A_set_based_insert_refuses_a_personal_text_and_names_the_action_only()
    {
        // No server is reached: the row is refused before any statement.
        await using var db = new HrDbContext(new AsyncLocalMultiTenantContextAccessor<TenantInfo>(),
            new DbContextOptionsBuilder<HrDbContext>().UseNpgsql("Host=nowhere.invalid;Database=none").Options);
        var row = new AuditLog(AuditLog.CandidateEntity, Guid.NewGuid(), CandidateAuditActions.ChangesRequested, null, null, "SECRET-TEXT", "actor", DateTimeOffset.UtcNow);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => db.InsertAuditLogsAsync([row], CancellationToken.None));

        Assert.Contains(CandidateAuditActions.ChangesRequested, refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-TEXT", refused.Message, StringComparison.Ordinal);
    }
}
