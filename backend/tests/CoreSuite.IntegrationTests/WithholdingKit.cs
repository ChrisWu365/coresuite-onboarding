using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// A worker made through the real flow with values nobody else writes (slice 40): the candidate was invited with one pay rate and
/// approved with another, so its history states amounts; it signed from a known address; it was activated, so an employee holds the payroll
/// copy. <see cref="Withheld"/> lists, per group, the text that must not appear in any response to a caller who lacks it.
/// </summary>
internal sealed record Worker(Guid CandidateId, Guid EmployeeId, string LegalName, Guid ProofId, Guid AgreementId, Guid SignedAgreementId)
{
    public const string ProofFileName = "marker-passport.pdf";
    public const string SignerIp = "203.0.113.77";
    public const string Address = "7 Marker Street, Wellington";
    public const string BirthDate = "1987-03-21";
    /// <summary>Far enough ahead to raise no task and within the ten years the portal accepts, whatever the year of the run.</summary>
    public static readonly string VisaExpiry = $"{DateTime.UtcNow.Year + 7}-04-02";
    public const string HealthText = "Kiwifruit marker allergy";
    public const string InvitedRate = "25.50";
    public const string ApprovedRate = "31.37";

    /// <summary>What each group guards, as written in a response. The IRD number and bank account come from <see cref="PortalTestKit.ValidTaxAndBank"/>.</summary>
    public static IReadOnlyList<string> Withheld(WithheldGroup group) => group switch
    {
        WithheldGroup.Personal => [BirthDate, Address, VisaExpiry, "49091850", "12-3456-7890123-00", SignerIp],
        WithheldGroup.Health => [HealthText],
        _ => [ApprovedRate, InvitedRate],
    };
}

internal static class WithholdingKit
{
    private static readonly ConditionalWeakTable<ApiFactory, Task<Worker>> Shared = new();

    /// <summary>One worker per host, built on first use and shared by the read-only tests (every test of a collection runs serially).</summary>
    public static Task<Worker> SharedWorkerAsync(this ApiFactory factory, HttpClient admin) =>
        Shared.GetValue(factory, _ => factory.NewWorkerAsync(admin));

    public static async Task<Worker> NewWorkerAsync(this ApiFactory factory, HttpClient admin)
    {
        var created = await CreateAsync(admin, requireReview: true);
        var token = TokenOf(created);
        var id = created.Candidate.Id;
        using var anonymous = factory.CreateClient();
        foreach (var (route, body) in new (string, object)[]
        {
            ("identity", Edit(ValidIdentity, ("dateOfBirth", Worker.BirthDate), ("address", Worker.Address))),
            ("right-to-work", new { status = "WorkVisa", visaExpiryDate = Worker.VisaExpiry }),
            ("tax-and-bank", ValidTaxAndBank),
            ("health", Edit(ValidHealth, ("allergies", new { yes = true, details = Worker.HealthText }))),
        })
        {
            using var saved = await PutStepAsync(anonymous, token, route, body);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        var proof = await UploadAsync(anonymous, token, Pdf(), DocumentTypeIds.RightToWork, Worker.ProofFileName);
        using (var submitted = await PostSubmitAsync(anonymous, token))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        using var approved = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = decimal.Parse(Worker.ApprovedRate, System.Globalization.CultureInfo.InvariantCulture) });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var approval = (await approved.Content.ReadFromJsonAsync<ApproveResponse>())!;
        var next = approval.SubmissionUrl[(ApiFactory.SpaOrigin + "/onboard/").Length..];

        var legalName = await factory.LegalNameAsync(id);
        using (var signed = await anonymous.PostSignAsync(next, Typed(legalName), Worker.SignerIp))
        {
            Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        }

        await factory.CompleteAllAsync(anonymous, next);
        using (var inducted = await anonymous.PostSignInductionAsync(next, TypedDeclaration(legalName), Worker.SignerIp))
        {
            Assert.Equal(HttpStatusCode.OK, inducted.StatusCode);
        }

        var employee = await ActivationKit.ActivateOkAsync(admin, id);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        return new Worker(id, employee.Id, legalName, proof.Id, detail.Agreement!.Document.Id, detail.Signature!.SignedDocumentId);
    }
}
