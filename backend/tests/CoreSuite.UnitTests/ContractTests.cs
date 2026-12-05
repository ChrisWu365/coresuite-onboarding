using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.ContractTestKit;

namespace CoreSuite.UnitTests;

public class ContractTests
{

    [Fact]
    [Trait("AC", "AC-04.1")]
    public void Create_starts_in_ready_to_send_with_the_trimmed_title_and_the_unsigned_document()
    {
        var employeeId = Guid.NewGuid();
        var documentId = Guid.NewGuid();

        var contract = Contract.Create(employeeId, "  Employment agreement  ", documentId);

        Assert.NotEqual(Guid.Empty, contract.Id);
        Assert.Equal(employeeId, contract.EmployeeId);
        Assert.Equal("Employment agreement", contract.Title);
        Assert.Equal(ContractStatus.ReadyToSend, contract.Status);
        Assert.Equal(documentId, contract.UnsignedDocumentId);
        Assert.Null(contract.SignedDocumentId);
        Assert.Null(contract.SentAt);
        Assert.Null(contract.SignedAt);
        Assert.Null(contract.ExpiresOn);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [Trait("AC", "AC-04.2")]
    public void Create_refuses_a_blank_title(string? title)
    {
        var exception = Assert.Throws<DomainException>(() => Contract.Create(Guid.NewGuid(), title!, Guid.NewGuid()));

        Assert.Equal(Contract.TitleRequired, exception.Error);
    }

    [Fact]
    [Trait("AC", "AC-04.2")]
    public void Create_accepts_200_characters_and_refuses_201()
    {
        Assert.Equal(200, NewContract(new string('a', 200)).Title.Length);

        var exception = Assert.Throws<DomainException>(() => NewContract(new string('a', 201)));

        Assert.Equal(Contract.TitleTooLong, exception.Error);
    }

    [Fact]
    public void Draft_becomes_ready_to_send_and_only_once()
    {
        var contract = NewContract();

        Refused(contract.MarkReady);
        Assert.Equal(ContractStatus.ReadyToSend, contract.Status);
    }

    [Fact]
    [Trait("AC", "AC-04.9")]
    public void Send_without_an_unsigned_document_is_rejected_and_changes_nothing()
    {
        // A row as EF Core would materialize it, but with no unsigned document.
        var contract = (Contract)Activator.CreateInstance(typeof(Contract), nonPublic: true)!;
        contract.MarkReady();

        Refused(() => contract.Send(Now, null));

        Assert.Equal(ContractStatus.ReadyToSend, contract.Status);
        Assert.Null(contract.SentAt);
    }

    [Fact]
    public void Send_stamps_sent_at_in_utc_and_the_sign_by_date()
    {
        var contract = NewContract();
        var expiresOn = NzToday.AddDays(7);

        contract.Send(new DateTimeOffset(2027, 6, 16, 0, 30, 0, TimeSpan.FromHours(12)), expiresOn);

        Assert.Equal(ContractStatus.Sent, contract.Status);
        Assert.Equal(Now, contract.SentAt);
        Assert.Equal(TimeSpan.Zero, contract.SentAt!.Value.Offset);
        Assert.Equal(expiresOn, contract.ExpiresOn);
    }

    [Fact]
    public void Send_uses_the_new_zealand_day_for_the_sign_by_date()
    {
        // In UTC it is still the 15th, in New Zealand the 16th: the 16th is not "after today", the 17th is.
        var rejected = NewContract();
        var exception = Assert.Throws<DomainException>(() => rejected.Send(Now, NzToday));
        Assert.Equal(Contract.ExpiryNotInFuture, exception.Error);
        Assert.Equal(ContractStatus.ReadyToSend, rejected.Status);

        var accepted = NewContract();
        accepted.Send(Now, NzToday.AddDays(1));
        Assert.Equal(ContractStatus.Sent, accepted.Status);
    }

    [Theory]
    [InlineData(ContractStatus.Sent)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    public void Send_is_rejected_unless_the_contract_is_ready_to_send(ContractStatus status)
    {
        var contract = Moved(status);

        Refused(() => contract.Send(Now, null));
        Assert.Equal(status, contract.Status);
    }

    [Fact]
    public void Sign_records_the_signed_document_and_the_time_in_utc()
    {
        var contract = SentContract();
        var signedId = Guid.NewGuid();

        contract.Sign(signedId, new DateTimeOffset(2027, 6, 17, 9, 0, 0, TimeSpan.FromHours(12)));

        Assert.Equal(ContractStatus.Signed, contract.Status);
        Assert.Equal(signedId, contract.SignedDocumentId);
        Assert.Equal(new DateTimeOffset(2027, 6, 16, 21, 0, 0, TimeSpan.Zero), contract.SignedAt);
    }

    [Fact]
    public void Sign_without_a_signed_document_is_rejected_and_changes_nothing()
    {
        var contract = SentContract();

        Refused(() => contract.Sign(Guid.Empty, Now));

        Assert.Equal(ContractStatus.Sent, contract.Status);
        Assert.Null(contract.SignedDocumentId);
        Assert.Null(contract.SignedAt);
    }

    [Theory]
    [InlineData(ContractStatus.ReadyToSend)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    public void Sign_is_rejected_unless_the_contract_was_sent(ContractStatus status)
    {
        var contract = status == ContractStatus.ReadyToSend ? NewContract() : Moved(status);

        Refused(() => contract.Sign(Guid.NewGuid(), Now));
        Assert.Equal(status, contract.Status);
    }

    [Fact]
    public void EnsureCanSign_accepts_a_sent_contract()
    {
        var contract = SentContract();

        contract.EnsureCanSign();

        Assert.Equal(ContractStatus.Sent, contract.Status);
    }

    [Theory]
    [InlineData(ContractStatus.ReadyToSend)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    [Trait("AC", "AC-04.11")]
    public void EnsureCanSign_refuses_every_status_but_sent_and_changes_nothing(ContractStatus status)
    {
        var contract = status == ContractStatus.ReadyToSend ? NewContract() : Moved(status);

        Refused(contract.EnsureCanSign);
        Assert.Equal(status, contract.Status);
    }

    [Theory]
    [InlineData(ContractStatus.ReadyToSend)]
    [InlineData(ContractStatus.Sent)]
    [Trait("AC", "AC-04.14")]
    public void Cancel_is_allowed_from_ready_to_send_and_sent(ContractStatus status)
    {
        var contract = status == ContractStatus.ReadyToSend ? NewContract() : Moved(status);

        contract.Cancel();

        Assert.Equal(ContractStatus.Cancelled, contract.Status);
    }

    [Theory]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    [Trait("AC", "AC-04.14")]
    public void Cancel_is_rejected_from_a_final_status(ContractStatus status)
    {
        var contract = Moved(status);

        Refused(contract.Cancel);
        Assert.Equal(status, contract.Status);
    }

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
}
