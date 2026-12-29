using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class TenantDeletionTests
{
    [Theory]
    [InlineData(TenantStatus.Trial, false)]
    [InlineData(TenantStatus.Trial, true)]
    [InlineData(TenantStatus.Active, false)]
    [InlineData(TenantStatus.Active, true)]
    [InlineData(TenantStatus.PastDue, false)]
    [InlineData(TenantStatus.PastDue, true)]
    [InlineData(TenantStatus.Suspended, false)]
    [InlineData(TenantStatus.Suspended, true)]
    [Trait("AC", "AC-60.3")]
    public void A_scheduled_company_is_closed_and_a_cancellation_gives_the_status_back(TenantStatus before, bool withExpiry)
    {
        DateTimeOffset? expiry = withExpiry ? new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero) : null;
        var tenant = Tenant.Create("t", "Company", before == TenantStatus.Trial ? TenantStatus.Trial : TenantStatus.Active, expiry);
        if (before is TenantStatus.PastDue or TenantStatus.Suspended)
        {
            tenant.MoveTo(before);
        }

        tenant.ScheduleDeletion();

        Assert.False(tenant.IsOpenOn(DateTimeOffset.UtcNow));
        Assert.True(tenant.IsOpenForExportOn(DateTimeOffset.UtcNow));
        Assert.Empty(tenant.AllowedStatuses());
        Assert.Throws<DomainException>(tenant.ScheduleDeletion);
        tenant.CancelDeletion();
        Assert.Equal((before, expiry), (tenant.Status, tenant.ExpiresAt));
        Assert.Throws<DomainException>(tenant.CancelDeletion);
    }

    [Fact]
    [Trait("AC", "AC-60.4")]
    public void A_deletion_is_due_after_ninety_days_and_moves_only_forward()
    {
        var deletion = TenantDeletion.Schedule("t", TenantDeletionReason.TrialEnded, Guid.NewGuid());

        Assert.Equal(deletion.RequestedAt.AddDays(90), deletion.DueAt);
        Assert.Throws<DomainException>(() => deletion.Complete(DateTimeOffset.UtcNow));
        deletion.DeleteRows(new Dictionary<string, long>(), 0, DateTimeOffset.UtcNow);
        Assert.Throws<DomainException>(() => deletion.Cancel(Guid.NewGuid(), DateTimeOffset.UtcNow));
        deletion.Complete(DateTimeOffset.UtcNow);
        Assert.Equal(TenantDeletionStatus.Completed, deletion.Status);
    }
}
