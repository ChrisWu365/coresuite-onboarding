using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>What the platform administrator needs from the tenant entity (slice 34): offered moves, moves by target, and the name.</summary>
public class TenantPlatformTests
{
    private static Tenant InStatus(TenantStatus status)
    {
        var tenant = Tenant.Create("t1", "Harbour", status is TenantStatus.Trial ? TenantStatus.Trial : TenantStatus.Active);
        switch (status)
        {
            case TenantStatus.PastDue: tenant.MarkPastDue(); break;
            case TenantStatus.Suspended: tenant.Suspend(); break;
        }

        return tenant;
    }

    [Theory]
    [Trait("AC", "AC-34.11")]
    [InlineData(TenantStatus.Trial, new[] { TenantStatus.Active, TenantStatus.Suspended })]
    [InlineData(TenantStatus.Active, new[] { TenantStatus.PastDue, TenantStatus.Suspended })]
    [InlineData(TenantStatus.PastDue, new[] { TenantStatus.Active, TenantStatus.Suspended })]
    [InlineData(TenantStatus.Suspended, new[] { TenantStatus.Active })]
    public void The_offered_statuses_are_the_machines_permitted_moves(TenantStatus from, TenantStatus[] expected) =>
        Assert.Equal(expected.Order(), InStatus(from).AllowedStatuses().Order());

    [Theory]
    [Trait("AC", "AC-34.11")]
    [InlineData(TenantStatus.Active, TenantStatus.Active)]
    [InlineData(TenantStatus.Active, TenantStatus.Trial)]
    [InlineData(TenantStatus.Suspended, TenantStatus.PastDue)]
    [InlineData(TenantStatus.Suspended, TenantStatus.Trial)]
    [InlineData(TenantStatus.Trial, TenantStatus.PastDue)]
    public void A_move_the_machine_does_not_allow_throws_a_conflict_and_changes_nothing(TenantStatus from, TenantStatus to)
    {
        var tenant = InStatus(from);

        var exception = Assert.Throws<DomainException>(() => tenant.MoveTo(to));

        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        Assert.Equal(from, tenant.Status);
    }

    [Fact]
    [Trait("AC", "AC-34.10")]
    public void A_suspended_trial_that_is_reactivated_ends_active()
    {
        var tenant = InStatus(TenantStatus.Trial);

        tenant.MoveTo(TenantStatus.Suspended);
        tenant.MoveTo(TenantStatus.Active);

        Assert.Equal(TenantStatus.Active, tenant.Status);
    }

    [Theory]
    [Trait("AC", "AC-34.27")]
    [InlineData("")]
    [InlineData("   ")]
    public void A_name_that_is_empty_is_refused_and_the_old_name_stays(string name)
    {
        var tenant = InStatus(TenantStatus.Active);

        Assert.Throws<ArgumentException>(() => tenant.Rename(name));
        Assert.Equal("Harbour", tenant.Name);
    }

    [Fact]
    [Trait("AC", "AC-34.27")]
    public void A_rename_changes_the_name()
    {
        var tenant = InStatus(TenantStatus.Active);

        tenant.Rename("Bay");

        Assert.Equal("Bay", tenant.Name);
    }

    [Fact]
    [Trait("AC", "AC-34.20")]
    public void The_reply_to_address_is_set_cleared_and_never_longer_than_its_column()
    {
        var tenant = InStatus(TenantStatus.Active);
        Assert.Null(tenant.ReplyTo);

        tenant.SetReplyTo("people@acme.example");
        Assert.Equal("people@acme.example", tenant.ReplyTo);
        tenant.SetReplyTo(null);
        Assert.Null(tenant.ReplyTo);

        Assert.Throws<ArgumentException>(() => tenant.SetReplyTo(new string('a', Tenant.ReplyToMaxLength + 1)));
    }
}
