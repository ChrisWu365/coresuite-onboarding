using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using CsCheck;

namespace CoreSuite.UnitTests;

/// <summary>The activation guard and the lifecycle state machine of <see cref="Employee"/>.</summary>
public class EmployeeActivationTests
{
    private const string Reason = "Signed on paper, scan to follow";

    private static Employee NewEmployee() => Employee.Create(Guid.NewGuid(), "Jane Doe", "jane@example.com", "Cook");

    private static string[] MissingItems(DomainException exception) =>
        Assert.IsType<string[]>(exception.Error.Extensions!["missingItems"]);

    [Fact]
    [Trait("AC", "AC-06.1")]
    public void A_ready_employee_becomes_active_without_an_override()
    {
        var employee = NewEmployee();

        employee.Activate([], null);

        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.2")]
    public void Unmet_items_without_an_override_refuse_with_the_items_and_change_nothing()
    {
        var employee = NewEmployee();
        string[] unmet = [ActivationReadiness.NoSignedContract, "H&S: 2 pending"];

        var exception = Assert.Throws<DomainException>(() => employee.Activate(unmet, null));

        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        Assert.Equal("activation_blocked", exception.Error.Code);
        Assert.Equal(unmet, MissingItems(exception));
        Assert.Equal(LifecycleStatus.OnboardingInProgress, employee.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.3")]
    public void A_valid_override_reason_activates_despite_unmet_items()
    {
        var employee = NewEmployee();

        employee.Activate([ActivationReadiness.NoSignedContract], Reason);

        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
    }

    [Theory]
    [Trait("AC", "AC-06.3")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void A_blank_override_reason_is_refused_even_when_nothing_is_unmet(string reason)
    {
        var employee = NewEmployee();

        var exception = Assert.Throws<DomainException>(() => employee.Activate([], reason));

        Assert.Equal(ErrorKind.Validation, exception.Error.Kind);
        Assert.Equal("overrideReason", exception.Error.Field);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, employee.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.3")]
    public void An_override_reason_may_have_at_most_500_characters()
    {
        Assert.True(Employee.IsValidOverrideReason(new string('a', 500)));
        Assert.True(Employee.IsValidOverrideReason("  " + new string('a', 500) + "  "));
        Assert.False(Employee.IsValidOverrideReason(new string('a', 501)));
        Assert.Throws<DomainException>(() => NewEmployee().Activate([], new string('a', 501)));
    }

    [Theory]
    [Trait("AC", "AC-06.4")]
    [InlineData(false)]
    [InlineData(true)]
    public void Activating_an_employee_who_is_not_onboarding_is_refused_as_a_transition(bool withOverride)
    {
        var employee = NewEmployee();
        employee.Activate([], null);

        var exception = Assert.Throws<DomainException>(() => employee.Activate([ActivationReadiness.NoSignedContract], withOverride ? Reason : null));

        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        Assert.Equal("employee_transition_refused", exception.Error.Code);
        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.2")]
    public void Readiness_lists_the_unmet_items_in_a_fixed_order()
    {
        var unmet = ActivationReadiness.Evaluate(
            [ContractStatus.Sent, ContractStatus.Cancelled],
            [HsAcknowledgementStatus.Pending, HsAcknowledgementStatus.Acknowledged, HsAcknowledgementStatus.Pending]);

        Assert.Equal(["No signed contract", "H&S: 2 pending"], unmet);
        Assert.Empty(ActivationReadiness.Evaluate([ContractStatus.Signed], [HsAcknowledgementStatus.Acknowledged]));
        Assert.Empty(ActivationReadiness.Evaluate([ContractStatus.Cancelled, ContractStatus.Signed], []));
    }

    [Fact]
    [Trait("AC", "AC-06.2")]
    [Trait("AC", "AC-06.3")]
    public void Activation_succeeds_without_an_override_exactly_when_signed_and_nothing_pending()
    {
        var contracts = Gen.Enum<ContractStatus>().List[0, 6];
        var acks = Gen.Bool.Select(pending => pending ? HsAcknowledgementStatus.Pending : HsAcknowledgementStatus.Acknowledged).List[0, 6];

        Gen.Select(contracts, acks).Sample(
            input =>
            {
                var (contractStatuses, ackStatuses) = input;
                var hasSigned = contractStatuses.Contains(ContractStatus.Signed);
                var pending = ackStatuses.Count(status => status == HsAcknowledgementStatus.Pending);
                List<string> expected = [];
                if (!hasSigned)
                {
                    expected.Add("No signed contract");
                }

                if (pending > 0)
                {
                    expected.Add($"H&S: {pending} pending");
                }

                var unmet = ActivationReadiness.Evaluate(contractStatuses, ackStatuses);
                Assert.Equal(expected, unmet);

                var plain = NewEmployee();
                if (hasSigned && pending == 0)
                {
                    plain.Activate(unmet, null);
                    Assert.Equal(LifecycleStatus.Active, plain.LifecycleStatus);
                }
                else
                {
                    var exception = Assert.Throws<DomainException>(() => plain.Activate(unmet, null));
                    Assert.Equal("activation_blocked", exception.Error.Code);
                    Assert.Equal(expected, MissingItems(exception));
                    Assert.Equal(LifecycleStatus.OnboardingInProgress, plain.LifecycleStatus);
                }

                var overridden = NewEmployee();
                overridden.Activate(unmet, Reason);
                Assert.Equal(LifecycleStatus.Active, overridden.LifecycleStatus);
            },
            iter: 1000);
    }
}
