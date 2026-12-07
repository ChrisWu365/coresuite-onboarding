using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the agreement tests: inviting with a filled wizard, the contracts a candidate owns, a failing converter.</summary>
internal static class AgreementKit
{
    /// <summary>Invites a candidate and fills the wizard through the portal; the candidate is ready to submit.</summary>
    public static async Task<(Guid Id, string Token)> InviteAndFillAsync(
        this ApiFactory factory, HttpClient admin, bool requireReview, string? email = null)
    {
        var created = await CreateAsync(admin, email, requireReview: requireReview);
        using var anonymous = factory.CreateClient();
        await CompleteWizardAsync(anonymous, TokenOf(created));
        return (created.Candidate.Id, TokenOf(created));
    }

    /// <summary>Invites, fills and submits (review off: the agreement is generated), returning the ids and the token.</summary>
    public static async Task<(Guid Id, string Token)> ContractReadyAsync(this ApiFactory factory, HttpClient admin)
    {
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false);
        using var anonymous = factory.CreateClient();
        using var submitted = await PostSubmitAsync(anonymous, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        return (id, token);
    }

    public static Task<List<Contract>> ContractsOfCandidateAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.Contracts.AsNoTracking().Where(contract => contract.CandidateId == candidateId).ToListAsync());

    public static Task<int> ContractCountAsync(this ApiFactory factory) =>
        factory.QueryAsync(db => db.Contracts.CountAsync());

    /// <summary>Runs <paramref name="act"/> while the converter fails as an unreachable Gotenberg would, and restores it afterwards.</summary>
    public static async Task<T> WithFailingConverterAsync<T>(this ApiFactory factory, Func<Task<T>> act)
    {
        factory.PdfConverter.BeforeConvert = () => throw new PdfConversionException("The converter is down.");
        try
        {
            return await act();
        }
        finally
        {
            factory.PdfConverter.BeforeConvert = null;
        }
    }

    /// <summary>Deactivates every active contract template through the API, runs <paramref name="act"/>, and reactivates exactly those.</summary>
    public static async Task<T> WithNoActiveTemplateAsync<T>(HttpClient admin, Func<Task<T>> act)
    {
        var active = (await admin.GetFromJsonAsync<List<ContractTemplateResponse>>(ContractTemplateKit.Url))!.Where(template => template.IsActive).ToList();
        foreach (var template in active)
        {
            using var response = await ContractTemplateKit.SetActiveAsync(admin, template.Id, false);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        try
        {
            return await act();
        }
        finally
        {
            foreach (var template in active)
            {
                using var response = await ContractTemplateKit.SetActiveAsync(admin, template.Id, true);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }
        }
    }
}
