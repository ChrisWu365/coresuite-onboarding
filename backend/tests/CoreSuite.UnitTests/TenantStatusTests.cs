using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using CsCheck;

namespace CoreSuite.UnitTests;

/// <summary>The tenant's status machine (AC-29.14) and the one access rule (AC-29.12, AC-37.6).</summary>
public class TenantStatusTests
{
    private static readonly DateTimeOffset Now = new(2027, 6, 15, 12, 30, 0, TimeSpan.Zero);

    public enum Move
    {
        Activate,
        MarkPastDue,
        Suspend,
    }

    /// <summary>Every status and every move: the design's table, listed pair by pair.</summary>
    private static readonly Dictionary<(TenantStatus From, Move Move), TenantStatus> Allowed = new()
    {
        [(TenantStatus.Trial, Move.Activate)] = TenantStatus.Active,
        [(TenantStatus.Trial, Move.Suspend)] = TenantStatus.Suspended,
        [(TenantStatus.Active, Move.MarkPastDue)] = TenantStatus.PastDue,
        [(TenantStatus.Active, Move.Suspend)] = TenantStatus.Suspended,
        [(TenantStatus.PastDue, Move.Activate)] = TenantStatus.Active,
        [(TenantStatus.PastDue, Move.Suspend)] = TenantStatus.Suspended,
        [(TenantStatus.Suspended, Move.Activate)] = TenantStatus.Active,
    };

    public static TheoryData<TenantStatus, Move> AllPairs()
    {
        var data = new TheoryData<TenantStatus, Move>();
        foreach (var status in Enum.GetValues<TenantStatus>())
        {
            foreach (var move in Enum.GetValues<Move>())
            {
                data.Add(status, move);
            }
        }

        return data;
    }

    private static Tenant In(TenantStatus status)
    {
        var tenant = Tenant.Create("t", "Company", status is TenantStatus.Trial ? TenantStatus.Trial : TenantStatus.Active);
        switch (status)
        {
            case TenantStatus.PastDue:
                tenant.MarkPastDue();
                break;
            case TenantStatus.Leaving:
                tenant.ScheduleDeletion();
                break;
            case TenantStatus.Suspended:
                tenant.Suspend();
                break;
        }

        Assert.Equal(status, tenant.Status);
        return tenant;
    }

    private static void Fire(Tenant tenant, Move move)
    {
        switch (move)
        {
            case Move.Activate:
                tenant.Activate();
                break;
            case Move.MarkPastDue:
                tenant.MarkPastDue();
                break;
            default:
                tenant.Suspend();
                break;
        }
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    [Trait("AC", "AC-29.14")]
    public void A_move_is_allowed_exactly_when_the_table_lists_it_and_a_refused_one_changes_nothing(TenantStatus from, Move move)
    {
        var tenant = In(from);
        tenant.SetExpiry(Now);

        if (Allowed.TryGetValue((from, move), out var target))
        {
            Fire(tenant, move);
            Assert.Equal(target, tenant.Status);
            return;
        }

        var refused = Assert.Throws<DomainException>(() => Fire(tenant, move));
        Assert.Equal(ErrorKind.Conflict, refused.Error.Kind);
        Assert.Equal(from, tenant.Status);
        Assert.Equal(Now, tenant.ExpiresAt);
    }

    [Theory]
    [InlineData(TenantStatus.Trial)]
    [InlineData(TenantStatus.Active)]
    [Trait("AC", "AC-29.14")]
    public void A_tenant_is_created_as_trial_or_active(TenantStatus status)
    {
        Assert.Equal(status, Tenant.Create("t", "Company", status).Status);
    }

    [Theory]
    [InlineData(TenantStatus.PastDue)]
    [InlineData(TenantStatus.Suspended)]
    [Trait("AC", "AC-29.14")]
    public void A_tenant_cannot_be_created_in_a_blocked_or_overdue_state(TenantStatus status)
    {
        Assert.Throws<ArgumentException>(() => Tenant.Create("t", "Company", status));
    }

    [Fact]
    [Trait("AC", "AC-29.12")]
    public void Setting_and_clearing_the_expiry_never_touches_the_status()
    {
        var tenant = In(TenantStatus.PastDue);

        tenant.SetExpiry(Now);
        Assert.Equal(Now, tenant.ExpiresAt);
        tenant.SetExpiry(null);

        Assert.Null(tenant.ExpiresAt);
        Assert.Equal(TenantStatus.PastDue, tenant.Status);
    }

    [Theory]
    [InlineData(TenantStatus.Trial, true)]
    [InlineData(TenantStatus.Active, true)]
    [InlineData(TenantStatus.PastDue, true)]
    [InlineData(TenantStatus.Suspended, false)]
    [Trait("AC", "AC-29.12")]
    public void Without_an_expiry_only_a_suspended_tenant_is_closed(TenantStatus status, bool open)
    {
        Assert.Equal(open, In(status).IsOpenOn(Now));
    }

    [Fact]
    [Trait("AC", "AC-37.6")]
    public void The_moment_of_expiry_itself_is_already_closed_and_a_future_one_is_open()
    {
        var tenant = In(TenantStatus.Active);

        tenant.SetExpiry(Now);
        Assert.False(tenant.IsOpenOn(Now));
        Assert.True(tenant.IsOpenOn(Now.AddTicks(-1)));
        Assert.False(tenant.IsOpenOn(Now.AddTicks(1)));
    }

    [Fact]
    [Trait("AC", "AC-29.12")]
    [Trait("AC", "AC-37.6")]
    public void For_any_status_expiry_and_time_access_is_not_suspended_and_not_yet_expired()
    {
        // Seconds from a fixed origin keep the generated moments exact; a missing expiry is one of the cases.
        Gen.Int[0, 3].Select(Gen.Int[-1, 1_000].Select(Gen.Int[0, 1_000]))
            .Sample(input =>
            {
                var (status, (expirySeconds, nowSeconds)) = input;
                var tenant = In((TenantStatus)status);
                DateTimeOffset? expiry = expirySeconds < 0 ? null : Now.AddSeconds(expirySeconds);
                tenant.SetExpiry(expiry);
                var now = Now.AddSeconds(nowSeconds);

                var expected = (TenantStatus)status != TenantStatus.Suspended && (expiry is null || expiry > now);

                return tenant.IsOpenOn(now) == expected;
            }, iter: 1000);
    }
}
