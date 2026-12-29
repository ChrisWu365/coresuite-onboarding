using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Employees.BulkAssignSite;
using CoreSuite.Modules.Hr.Features.HsDocuments.BulkAssignHsDocuments;
using CoreSuite.Modules.Hr.Features.HsDocuments.BulkEmailHsLinks;
using CsCheck;

namespace CoreSuite.UnitTests;

/// <summary>The decision a bulk action takes per person, against the rules of the single action.</summary>
public class BulkDecisionTests
{
    private static readonly DateOnly Start = new(2027, 3, 1);

    private static BulkPersonFacts Person(LifecycleStatus status = LifecycleStatus.Active, DateOnly? start = null) =>
        new(Guid.NewGuid(), "A Person", status, start);

    [Fact]
    [Trait("AC", "AC-53.14")]
    public void A_site_leaves_out_who_has_left_starts_later_or_is_there_already()
    {
        Assert.Equal(BulkOutcome.NotFound, BulkAssignSiteHandler.Decide(null, Start, false));
        Assert.Equal(BulkOutcome.HasLeft, BulkAssignSiteHandler.Decide(Person(LifecycleStatus.Inactive), Start, false));
        Assert.Equal(BulkOutcome.StartsLater, BulkAssignSiteHandler.Decide(Person(start: Start.AddDays(1)), Start, false));
        Assert.Equal(BulkOutcome.AlreadyAssigned, BulkAssignSiteHandler.Decide(Person(), Start, true));
        Assert.Equal(BulkOutcome.Done, BulkAssignSiteHandler.Decide(Person(LifecycleStatus.OffboardingInProgress, Start), Start, false));
    }

    [Fact]
    [Trait("AC", "AC-53.16")]
    public void Documents_leave_out_who_is_leaving_or_has_them_all()
    {
        Assert.Equal(BulkOutcome.NotFound, BulkAssignHsDocumentsHandler.Decide(null, 1));
        Assert.Equal(BulkOutcome.NotEligible, BulkAssignHsDocumentsHandler.Decide(Person(LifecycleStatus.OffboardingInProgress), 1));
        Assert.Equal(BulkOutcome.NotEligible, BulkAssignHsDocumentsHandler.Decide(Person(LifecycleStatus.Inactive), 0));
        Assert.Equal(BulkOutcome.AlreadyAssigned, BulkAssignHsDocumentsHandler.Decide(Person(), 0));
        Assert.Equal(BulkOutcome.Done, BulkAssignHsDocumentsHandler.Decide(Person(LifecycleStatus.OnboardingInProgress), 2));
    }

    [Fact]
    [Trait("AC", "AC-53.18")]
    public void Links_leave_out_who_is_leaving_waits_for_an_email_or_got_a_link_today()
    {
        Assert.Equal(BulkOutcome.NotFound, BulkEmailHsLinksHandler.Decide(null, false, false));
        Assert.Equal(BulkOutcome.NotEligible, BulkEmailHsLinksHandler.Decide(Person(LifecycleStatus.Inactive), true, true));
        Assert.Equal(BulkOutcome.EmailWaiting, BulkEmailHsLinksHandler.Decide(Person(), true, true));
        Assert.Equal(BulkOutcome.LinkRecent, BulkEmailHsLinksHandler.Decide(Person(), false, true));
        Assert.Equal(BulkOutcome.Done, BulkEmailHsLinksHandler.Decide(Person(), false, false));
    }

    [Fact]
    [Trait("AC", "AC-53.8")]
    public void Nobody_is_done_who_breaks_a_rule_of_the_single_action() =>
        Gen.Select(Gen.Int[0, 3], Gen.Int[-2, 2], Gen.Bool, Gen.Bool, Gen.Int[0, 3]).Sample((status, offset, first, second, missing) =>
        {
            var person = Person((LifecycleStatus)status, Start.AddDays(offset));
            var eligible = person.Status is LifecycleStatus.Active or LifecycleStatus.OnboardingInProgress;
            Assert.Equal(
                person.Status != LifecycleStatus.Inactive && offset <= 0 && !first,
                BulkAssignSiteHandler.Decide(person, Start, first) == BulkOutcome.Done);
            Assert.Equal(eligible && missing > 0, BulkAssignHsDocumentsHandler.Decide(person, missing) == BulkOutcome.Done);
            Assert.Equal(eligible && !first && !second, BulkEmailHsLinksHandler.Decide(person, first, second) == BulkOutcome.Done);
        });
}
