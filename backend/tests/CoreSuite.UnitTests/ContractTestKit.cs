using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>Contracts in each status, for the contract state machine tests.</summary>
internal static class ContractTestKit
{
    // 2027-06-15 12:30 UTC is already 2027-06-16 00:30 in Pacific/Auckland (UTC+12 in winter).
    internal static readonly DateTimeOffset Now = new(2027, 6, 15, 12, 30, 0, TimeSpan.Zero);
    internal static readonly DateOnly NzToday = new(2027, 6, 16);

    internal static Contract NewContract(string title = "Employment agreement") => Contract.Create(Guid.NewGuid(), title, Guid.NewGuid());

    internal static Contract SentContract(DateOnly? expiresOn = null)
    {
        var contract = NewContract();
        contract.Send(Now, expiresOn);
        return contract;
    }

    internal static Contract Moved(ContractStatus target)
    {
        var contract = NewContract();
        switch (target)
        {
            case ContractStatus.Sent:
                contract.Send(Now, null);
                break;
            case ContractStatus.Signed:
                contract.Send(Now, null);
                contract.Sign(Guid.NewGuid(), Now);
                break;
            case ContractStatus.Cancelled:
                contract.Cancel();
                break;
            case ContractStatus.Expired:
                contract.Send(Now, NzToday.AddDays(1));
                contract.Expire(NzToday.AddDays(2));
                break;
        }

        return contract;
    }

    internal static DomainException Refused(Action action)
    {
        var exception = Assert.Throws<DomainException>(action);
        Assert.Equal("contract_transition_refused", exception.Error.Code);
        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        return exception;
    }
}
