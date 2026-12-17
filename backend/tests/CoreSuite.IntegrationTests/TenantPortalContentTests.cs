using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Each portal link shows and changes the data of its own tenant only: agreement, H&amp;S versions, documents and emails (AC-29.23).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantPortalContentTests(ApiFactory factory)
{
    private sealed record Journey(Guid Id, string Token, string Name, string MandatoryTitle, string AgreementTitle, CandidateFormResponse Form);

    [Fact]
    [Trait("AC", "AC-29.23")]
    public async Task Each_candidate_link_shows_its_own_name_documents_agreement_and_induction()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var ofA = await SignedAsync(a, "Alice of A");
        var ofB = await SignedAsync(b, "Bob of B");
        using var client = factory.CreateClient();

        foreach (var (own, other, tenant, otherTenant) in new[] { (ofA, ofB, a, b), (ofB, ofA, b, a) })
        {
            var form = own.Form;
            Assert.Equal(own.Name, form.FullName);

            // The documents of the form are rows of the candidate (the agreement files are there too, but not on the form), never the other candidate's.
            List<Guid> expectedDocuments;
            using (TenantScopeKit.Working(tenant.TenantId))
            {
                expectedDocuments = [.. (await factory.DocumentsOfAsync(own.Id)).Select(document => document.Id)];
            }

            Assert.NotEmpty(form.Documents);
            Assert.All(form.Documents, document => Assert.Contains(document.Id, expectedDocuments));
            Assert.DoesNotContain(form.Documents, document => other.Form.Documents.Any(foreign => foreign.Id == document.Id));

            // The agreement is made from a template of the candidate's tenant.
            Assert.Contains(own.AgreementTitle, await TemplateTitlesAsync(tenant));
            Assert.DoesNotContain(own.AgreementTitle, await TemplateTitlesAsync(otherTenant));
            using var signedPdf = await client.GetAsync($"{PortalUrl}/{own.Token}/agreement/signed");
            Assert.Equal(HttpStatusCode.OK, signedPdf.StatusCode);

            // The induction lists the H&S versions locked at the invite: its tenant's mandatory document, never the other's.
            var induction = await client.GetInductionAsync(own.Token);
            Assert.Contains(induction.Items, item => item.Title == own.MandatoryTitle);
            Assert.DoesNotContain(induction.Items, item => item.Title == other.MandatoryTitle);
            Assert.Contains(own.MandatoryTitle, await HsTitlesAsync(tenant));
            Assert.DoesNotContain(other.MandatoryTitle, await HsTitlesAsync(tenant));
        }
    }

    [Fact]
    [Trait("AC", "AC-29.23")]
    public async Task A_link_email_is_made_from_the_wording_of_the_links_own_tenant()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        await EmailTemplateKit.SaveOkAsync(a.Admin, EmailTemplateKey.LinkResent, "Subject of A", "LINK-WORDS-OF-A {{Name}} {{Link}} {{ExpiresAt}}");
        await EmailTemplateKit.SaveOkAsync(b.Admin, EmailTemplateKey.LinkResent, "Subject of B", "LINK-WORDS-OF-B {{Name}} {{Link}} {{ExpiresAt}}");
        try
        {
            using var client = factory.CreateClient();
            var mails = new List<(string Marker, string Other, SentEmail Mail)>();
            foreach (var (tenant, marker, other) in new[] { (a, "LINK-WORDS-OF-A", "LINK-WORDS-OF-B"), (b, "LINK-WORDS-OF-B", "LINK-WORDS-OF-A") })
            {
                var email = UniqueEmail("resend");
                using var working = TenantScopeKit.Working(tenant.TenantId);
                var created = await CreateAsync(tenant.Admin, email);
                await factory.ExpireLinkAsync(created.Candidate.Id);

                using var resend = await client.PostAsync($"{PortalUrl}/{TokenOf(created)}/resend-link", content: null);

                Assert.True(resend.IsSuccessStatusCode, $"Resending the link answered {(int)resend.StatusCode}.");
                mails.Add((marker, other, Assert.Single(factory.SentTo(email))));
            }

            foreach (var (marker, other, mail) in mails)
            {
                Assert.Contains(marker, mail.Body, StringComparison.Ordinal);
                Assert.DoesNotContain(other, mail.Body, StringComparison.Ordinal);
            }
        }
        finally
        {
            await EmailTemplateKit.ResetAsync(a.Admin, EmailTemplateKey.LinkResent);
            await EmailTemplateKit.ResetAsync(b.Admin, EmailTemplateKey.LinkResent);
        }
    }

    // A candidate of the tenant who filled the wizard, submitted (the agreement is made) and signed it, so every part of the portal has data.
    private async Task<Journey> SignedAsync(TenantData tenant, string name)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        var title = InductionKit.NewTitle();
        await InductionKit.MandatoryDocumentAsync(tenant.Admin, title);
        // A title of its own: another test may have made the newest active template of both tenants with one title.
        var template = await ContractTemplateKit.CreateOkAsync(tenant.Admin, $"Agreement {Guid.NewGuid():N}");
        var created = await CreateAsync(tenant.Admin, fullName: name, contractTemplateId: template.Id);
        var token = TokenOf(created);
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, token);
        // Read while the form is still open to the candidate.
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        using var submitted = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        // Read before signing: once signed, the unsigned agreement is no longer served.
        var agreement = (await client.GetFromJsonAsync<CandidateAgreementResponse>($"{PortalUrl}/{token}/agreement"))!;
        using var pdf = await client.GetAsync($"{PortalUrl}/{token}/agreement/pdf");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        (await factory.SignOkAsync(token, await factory.LegalNameAsync(created.Candidate.Id))).Dispose();
        return new Journey(created.Candidate.Id, token, name, title, agreement.Title, form);
    }

    private static async Task<List<string>> TemplateTitlesAsync(TenantData tenant) =>
        [.. (await tenant.Admin.GetFromJsonAsync<List<ContractTemplateResponse>>("/api/admin/contract-templates"))!.Select(template => template.Title)];

    private static async Task<List<string>> HsTitlesAsync(TenantData tenant) =>
        [.. (await tenant.Admin.GetFromJsonAsync<List<HsDocumentResponse>>("/api/admin/hs-documents"))!.Select(document => document.Title)];
}
