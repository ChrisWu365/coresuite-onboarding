using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using static CoreSuite.UnitTests.ContractTestKit;

namespace CoreSuite.UnitTests;

public class ContractFinalStatusTests
{
    [Fact]
    [Trait("AC", "AC-04.12")]
    public void A_signed_contract_is_final_every_transition_is_rejected()
    {
        var contract = Moved(ContractStatus.Signed);
        var signedId = contract.SignedDocumentId;

        Refused(contract.MarkReady);
        Refused(contract.Cancel);
        Refused(() => contract.Send(Now, null));
        Refused(() => contract.Expire(DateOnly.MaxValue));
        Refused(() => contract.Sign(Guid.NewGuid(), Now));

        Assert.Equal(ContractStatus.Signed, contract.Status);
        Assert.Equal(signedId, contract.SignedDocumentId);
    }

    [Fact]
    [Trait("AC", "AC-04.12")]
    public void Cancelled_and_expired_contracts_are_final()
    {
        foreach (var status in new[] { ContractStatus.Cancelled, ContractStatus.Expired })
        {
            var contract = Moved(status);

            Refused(contract.MarkReady);
            Refused(contract.Cancel);
            Refused(() => contract.Send(Now, null));
            Refused(() => contract.Sign(Guid.NewGuid(), Now));
            Refused(() => contract.Expire(DateOnly.MaxValue));
            Assert.Equal(status, contract.Status);
        }
    }

    [Fact]
    public void EffectiveStatus_turns_a_sent_contract_into_expired_the_day_after_its_sign_by_date()
    {
        var contract = SentContract(NzToday.AddDays(3));

        Assert.Equal(ContractStatus.Sent, contract.EffectiveStatus(NzToday.AddDays(3)));
        Assert.Equal(ContractStatus.Expired, contract.EffectiveStatus(NzToday.AddDays(4)));
        Assert.Equal(ContractStatus.Sent, contract.Status);
    }

    [Fact]
    public void EffectiveStatus_never_expires_a_contract_without_a_sign_by_date_or_one_that_is_not_sent()
    {
        Assert.Equal(ContractStatus.Sent, SentContract().EffectiveStatus(DateOnly.MaxValue));
        Assert.Equal(ContractStatus.ReadyToSend, NewContract().EffectiveStatus(DateOnly.MaxValue));
        Assert.Equal(ContractStatus.Cancelled, Moved(ContractStatus.Cancelled).EffectiveStatus(DateOnly.MaxValue));
        Assert.Equal(ContractStatus.Signed, Moved(ContractStatus.Signed).EffectiveStatus(DateOnly.MaxValue));
    }

    [Fact]
    [Trait("AC", "AC-04.1")]
    public void A_new_contract_is_offered_to_an_employee_in_onboarding_or_active()
    {
        Assert.True(Contract.IsAllowedFor(LifecycleStatus.OnboardingInProgress));
        Assert.True(Contract.IsAllowedFor(LifecycleStatus.Active));
        Assert.False(Contract.IsAllowedFor(LifecycleStatus.OffboardingInProgress));
        Assert.False(Contract.IsAllowedFor(LifecycleStatus.Inactive));
    }
}
