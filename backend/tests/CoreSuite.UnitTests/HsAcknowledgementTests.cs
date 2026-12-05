using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class HsAcknowledgementTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 1, 0, 0, TimeSpan.FromHours(13));

    private static HsAcknowledgement NewRow() => HsAcknowledgement.Create(Guid.NewGuid(), Guid.NewGuid(), 2, Now);

    [Fact]
    [Trait("AC", "AC-05.6")]
    public void Create_starts_pending_with_the_assignment_time_in_utc()
    {
        var employeeId = Guid.NewGuid();
        var documentId = Guid.NewGuid();

        var row = HsAcknowledgement.Create(employeeId, documentId, 3, Now);

        Assert.NotEqual(Guid.Empty, row.Id);
        Assert.Equal((employeeId, documentId, 3), (row.EmployeeId, row.HsDocumentId, row.DocumentVersion));
        Assert.Equal(HsAcknowledgementStatus.Pending, row.Status);
        Assert.Equal(Now.ToUniversalTime(), row.AssignedAt);
        Assert.Equal(TimeSpan.Zero, row.AssignedAt.Offset);
        Assert.Null(row.AcknowledgedAt);
        Assert.Null(row.AcknowledgedByUserId);
    }

    [Fact]
    public void Create_refuses_missing_ids_and_a_version_below_one()
    {
        Assert.Throws<ArgumentException>(() => HsAcknowledgement.Create(Guid.Empty, Guid.NewGuid(), 1, Now));
        Assert.Throws<ArgumentException>(() => HsAcknowledgement.Create(Guid.NewGuid(), Guid.Empty, 1, Now));
        Assert.Throws<ArgumentException>(() => HsAcknowledgement.Create(Guid.NewGuid(), Guid.NewGuid(), 0, Now));
    }

    [Fact]
    [Trait("AC", "AC-05.5")]
    public void Acknowledge_moves_pending_to_acknowledged_and_stamps_utc_time_and_actor()
    {
        var row = NewRow();
        var userId = Guid.NewGuid();

        row.Acknowledge(Now, userId);

        Assert.Equal(HsAcknowledgementStatus.Acknowledged, row.Status);
        Assert.Equal(Now.ToUniversalTime(), row.AcknowledgedAt);
        Assert.Equal(userId, row.AcknowledgedByUserId);
    }

    [Fact]
    public void Acknowledge_through_the_employee_link_records_no_user()
    {
        var row = NewRow();

        row.Acknowledge(Now);

        Assert.Equal(HsAcknowledgementStatus.Acknowledged, row.Status);
        Assert.Null(row.AcknowledgedByUserId);
    }

    [Fact]
    public void Acknowledged_is_final_and_a_second_acknowledge_changes_nothing()
    {
        var row = NewRow();
        row.Acknowledge(Now);

        var exception = Assert.Throws<DomainException>(() => row.Acknowledge(Now.AddHours(1), Guid.NewGuid()));

        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        Assert.Equal("hs_acknowledgement_transition_refused", exception.Error.Code);
        Assert.Equal(Now.ToUniversalTime(), row.AcknowledgedAt);
        Assert.Null(row.AcknowledgedByUserId);
    }

    [Fact]
    [Trait("AC", "AC-05.8")]
    public void Only_onboarding_and_active_employees_are_eligible()
    {
        Assert.True(HsAcknowledgement.IsEligible(LifecycleStatus.OnboardingInProgress));
        Assert.True(HsAcknowledgement.IsEligible(LifecycleStatus.Active));
        Assert.False(HsAcknowledgement.IsEligible(LifecycleStatus.OffboardingInProgress));
        Assert.False(HsAcknowledgement.IsEligible(LifecycleStatus.Inactive));
        Assert.Equal(
            [LifecycleStatus.OnboardingInProgress, LifecycleStatus.Active], HsAcknowledgement.AllowedStatuses().Order());
    }
}
