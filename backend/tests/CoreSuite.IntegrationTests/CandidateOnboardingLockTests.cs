using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Every wizard request takes the candidate's row lock by link before it reads. Each test holds <c>FOR KEY SHARE</c> on the
/// row from another transaction (it conflicts only with the handler's <c>FOR UPDATE</c>, see 03-verification section 3):
/// the request must still be waiting after two seconds and succeed once the lock is released.
/// </summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateOnboardingLockTests(ApiFactory factory)
{
    private const int Parallel = 6;

    private static readonly string[] ProofContentTypes = ["application/pdf", "image/png"];

    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Theory]
    [Trait("AC", "AC-10.18")]
    [InlineData("identity")]
    [InlineData("right-to-work")]
    [InlineData("tax-and-bank")]
    [InlineData("health")]
    public async Task A_step_save_waits_for_the_row_lock_and_then_saves(string step)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var body = ValidSteps.Single(valid => valid.Route == step).Body;

        using var response = await factory.SendWhileKeyShareLockedAsync(id, () => PutStepAsync(client, token, step, body));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.NotNull(step switch
        {
            "identity" => row.LegalFirstName,
            "right-to-work" => row.WorkRightsStatus?.ToString(),
            "tax-and-bank" => row.IrdNumber,
            _ => row.HealthDeclarations?.ToString(),
        });
    }

    [Fact]
    [Trait("AC", "AC-10.18")]
    public async Task An_upload_of_the_proof_waits_for_the_row_lock_and_then_stores_it()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await factory.SendWhileKeyShareLockedAsync(
            id, () => PostUploadAsync(client, token, Pdf(), DocumentTypeIds.RightToWork));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await factory.DocumentsOfAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-10.18")]
    public async Task A_submit_waits_for_the_row_lock_and_then_submits()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        await factory.CompleteDetailsAsync(id);

        using var response = await factory.SendWhileKeyShareLockedAsync(id, () => PostSubmitAsync(client, token));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-10.18")]
    public async Task Simultaneous_saves_of_one_step_all_succeed_and_leave_one_consistent_answer()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel)
            .Select(index => PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalLastName", $"Doe{index}"), ("address", $"{index} Queen Street")))));

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            var row = await factory.CandidateAsync(id);
            // One request's answers as a whole: the surname and the address are from the same save.
            var index = int.Parse(row.LegalLastName!["Doe".Length..], System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal($"{index} Queen Street", row.Address);
            // Every save is traced: one row per request, each naming the step and nothing else.
            Assert.Equal(
                [CandidateAuditActions.Created, .. Enumerable.Repeat(CandidateAuditActions.StepSaved, Parallel)], await factory.AuditActionsAsync(id));
            Assert.All((await factory.AuditLogsAsync(id)).Skip(1), log => Assert.Equal("Identity", log.Reason));
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }

    [Fact]
    [Trait("AC", "AC-10.18")]
    public async Task Simultaneous_proof_uploads_in_different_formats_leave_one_row_and_one_file()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[100]];

        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(index => index % 2 == 0
            ? PostUploadAsync(client, token, Pdf(1000 + index), DocumentTypeIds.RightToWork, $"p{index}.pdf")
            : PostUploadAsync(client, token, png, DocumentTypeIds.RightToWork, $"p{index}.png", "image/png")));

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
            var row = Assert.Single(await factory.DocumentsOfAsync(id));
            var added = factory.StoredFiles().Except(filesBefore).ToList();
            Assert.Equal(Path.GetFullPath(factory.StoredPath(row.StorageKey)), Path.GetFullPath(Assert.Single(added)));
            Assert.Contains(row.ContentType, ProofContentTypes);
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }

    [Fact]
    [Trait("AC", "AC-10.18")]
    public async Task A_step_save_and_the_submit_at_the_same_moment_end_in_one_of_the_two_orders()
    {
        using var client = factory.CreateClient();
        for (var round = 0; round < 5; round++)
        {
            var (id, token) = await NewCandidateAsync();
            await factory.CompleteDetailsAsync(id);

            var saving = PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalLastName", "Changed")));
            var submitting = PostSubmitAsync(client, token);
            using var save = await saving;
            using var submit = await submitting;

            Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
            var row = await factory.CandidateAsync(id);
            Assert.Equal(CandidateStatus.ContractReady, row.Status);
            if (save.StatusCode == HttpStatusCode.OK)
            {
                // Saved first: the submitted record carries the change.
                Assert.Equal("Changed", row.LegalLastName);
            }
            else
            {
                // Submitted first: the form was locked, the change was refused and nothing of it was stored.
                Assert.Equal("locked", await ForbiddenReasonAsync(save));
                Assert.Equal("Doe", row.LegalLastName);
            }
        }
    }
}
