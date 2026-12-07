using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.ContractTestKit;

namespace CoreSuite.UnitTests;

public class ContractExpiryTests
{
    [Fact]
    public void Expire_is_allowed_for_a_sent_contract_after_its_sign_by_date()
    {
        var contract = SentContract(NzToday.AddDays(3));

        contract.Expire(NzToday.AddDays(4));

        Assert.Equal(ContractStatus.Expired, contract.Status);
    }

    [Fact]
    public void Expire_is_rejected_on_the_sign_by_day_itself_and_without_a_sign_by_date()
    {
        var withDate = SentContract(NzToday.AddDays(3));
        var withoutDate = SentContract();

        Refused(() => withDate.Expire(NzToday.AddDays(3)));
        Refused(() => withoutDate.Expire(DateOnly.MaxValue));

        Assert.Equal(ContractStatus.Sent, withDate.Status);
        Assert.Equal(ContractStatus.Sent, withoutDate.Status);
    }

    [Theory]
    [InlineData(ContractStatus.ReadyToSend)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    public void Expire_is_rejected_unless_the_contract_is_sent(ContractStatus status)
    {
        var contract = status == ContractStatus.ReadyToSend ? NewContract() : Moved(status);

        Refused(() => contract.Expire(DateOnly.MaxValue));
        Assert.Equal(status, contract.Status);
    }

    [Fact]
    [Trait("AC", "AC-13.23")]
    public void A_candidates_agreement_moves_to_the_employee_once_and_keeps_its_status_and_candidate()
    {
        var candidateId = Guid.NewGuid();
        var contract = Contract.CreateForCandidate(candidateId, "Agreement", Guid.NewGuid());
        contract.Send(DateTimeOffset.UtcNow, null);
        var employeeId = Guid.NewGuid();

        contract.AssignToEmployee(employeeId);

        Assert.Equal(employeeId, contract.EmployeeId);
        Assert.Equal(candidateId, contract.CandidateId);
        Assert.Equal(ContractStatus.Sent, contract.Status);
        var exception = Assert.Throws<DomainException>(() => contract.AssignToEmployee(Guid.NewGuid()));
        Assert.Equal("contract_already_assigned", exception.Error.Code);
        Assert.Equal(employeeId, contract.EmployeeId);
    }
}
