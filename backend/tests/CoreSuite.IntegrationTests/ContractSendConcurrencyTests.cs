using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using static CoreSuite.IntegrationTests.ContractKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Send runs under the contract's row lock, with the email inside it (AC-04.19).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractSendConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>Holds the first email inside the send until <see cref="Release"/> is called, so another request can arrive meanwhile.</summary>
    private sealed class EmailGate
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Entered => _entered.Task;

        public async Task PassAsync()
        {
            _entered.TrySetResult();
            await _release.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }

        public void Release() => _release.TrySetResult();
    }

    [Fact]
    [Trait("AC", "AC-04.19")]
    public async Task A_cancel_arriving_during_a_send_waits_for_it_then_cancels_the_sent_contract()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        var emailsBefore = factory.EmailSender.Attempts;
        var gate = new EmailGate();
        factory.EmailSender.BeforeSend = gate.PassAsync;
        try
        {
            var send = SendAsync(admin, contract.Id);
            await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));
            var cancel = CancelAsync(admin, contract.Id);

            await BlockedRequest.WaitAsync(cancel, TimeSpan.FromSeconds(2));
            Assert.False(cancel.IsCompleted, "The cancel finished while the send held the contract's row lock.");
            gate.Release();
            using var sendResponse = await send.WaitAsync(TimeSpan.FromSeconds(30));
            using var cancelResponse = await cancel.WaitAsync(TimeSpan.FromSeconds(30));

            // Serialized: the send won, and the cancel then met a Sent contract (cancelling it is allowed).
            Assert.Equal(HttpStatusCode.OK, sendResponse.StatusCode);
            Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
            gate.Release();
        }

        Assert.Equal(emailsBefore + 1, factory.EmailSender.Attempts);
        Assert.Equal(ContractStatus.Cancelled, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        Assert.Equal(
            [ContractAuditActions.Created, ContractAuditActions.Sent, ContractAuditActions.Cancelled],
            (await factory.ContractAuditAsync(contract.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-04.19")]
    public async Task Two_simultaneous_sends_give_one_200_one_409_and_one_email()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        var emailsBefore = factory.EmailSender.Attempts;
        var gate = new EmailGate();
        factory.EmailSender.BeforeSend = gate.PassAsync;
        HttpResponseMessage[] responses;
        try
        {
            var first = SendAsync(admin, contract.Id);
            await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));
            var second = SendAsync(admin, contract.Id);
            await BlockedRequest.WaitAsync(second, TimeSpan.FromSeconds(2));
            Assert.False(second.IsCompleted, "The second send finished while the first held the contract's row lock.");
            gate.Release();
            responses = await Task.WhenAll(first, second);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
            gate.Release();
        }

        try
        {
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        Assert.Equal(emailsBefore + 1, factory.EmailSender.Attempts);
        Assert.Single(await factory.ContractAuditAsync(contract.Id), log => log.Action == ContractAuditActions.Sent);
    }
}
