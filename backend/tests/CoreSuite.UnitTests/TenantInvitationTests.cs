using CoreSuite.Modules.Identity.Members;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class TenantInvitationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static TenantInvitation NewInvitation(string email = "  Dana.Lee@Example.com ") =>
        TenantInvitation.Create("t-1", email, Guid.NewGuid(), new string('a', 64), Guid.NewGuid(), Now);

    [Fact]
    [Trait("AC", "AC-33.1")]
    public void A_new_invitation_is_pending_for_seven_days_and_keeps_the_address_trimmed()
    {
        var invitation = NewInvitation();

        Assert.Equal(InvitationStatus.Pending, invitation.Status);
        Assert.Equal(Now.AddDays(7), invitation.ExpiresAt);
        Assert.Equal("Dana.Lee@Example.com", invitation.Email);
    }

    [Fact]
    [Trait("AC", "AC-33.3")]
    public void Case_and_spaces_never_make_a_second_address()
    {
        Assert.Equal("DANA.LEE@EXAMPLE.COM", TenantInvitation.Normalize("  dana.lee@example.com "));
        Assert.Equal(NewInvitation("A@b.co").NormalizedEmail, NewInvitation(" a@B.CO").NormalizedEmail);
    }

    [Fact]
    [Trait("AC", "AC-33.5")]
    public void Resending_replaces_the_token_and_starts_seven_new_days_even_after_expiry()
    {
        var invitation = NewInvitation();
        var later = Now.AddDays(9);
        Assert.True(invitation.IsExpiredOn(later));

        invitation.Resend(new string('b', 64), Guid.NewGuid(), later);

        Assert.Equal(new string('b', 64), invitation.TokenHash);
        Assert.Equal(later.AddDays(7), invitation.ExpiresAt);
        Assert.False(invitation.IsExpiredOn(later));
        Assert.Equal(InvitationStatus.Pending, invitation.Status);
    }

    [Fact]
    [Trait("AC", "AC-33.11")]
    public void An_invitation_is_expired_from_the_moment_of_its_expiry_and_only_while_pending()
    {
        var invitation = NewInvitation();

        Assert.False(invitation.IsExpiredOn(invitation.ExpiresAt.AddTicks(-1)));
        Assert.True(invitation.IsExpiredOn(invitation.ExpiresAt));
        invitation.Revoke();
        Assert.False(invitation.IsExpiredOn(invitation.ExpiresAt.AddDays(1)));
    }

    [Theory]
    [Trait("AC", "AC-33.6")]
    [InlineData(true)]
    [InlineData(false)]
    public void Accepted_and_revoked_are_final(bool accepted)
    {
        var invitation = NewInvitation();
        if (accepted)
        {
            invitation.Accept();
        }
        else
        {
            invitation.Revoke();
        }

        var status = invitation.Status;
        foreach (var move in new Action[] { invitation.Accept, invitation.Revoke, () => invitation.Resend("c", Guid.NewGuid(), Now) })
        {
            var refused = Assert.Throws<DomainException>(move);
            Assert.Equal(TenantInvitation.NotPending, refused.Error);
        }

        Assert.Equal(status, invitation.Status);
        Assert.Equal(new string('a', 64), invitation.TokenHash);
    }
}
