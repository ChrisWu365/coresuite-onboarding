using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the public candidate portal tests (the secret-link endpoints and the documents behind them).</summary>
internal static partial class PortalTestKit
{
    public const string PortalUrl = "/api/public/candidates";

    public const string DocumentsUrl = "/api/admin/documents";

    /// <summary>A recognisable text inside every generated PDF: it must never be readable in the stored file.</summary>
    public const string PdfMarker = "CONFIDENTIAL-PASSPORT-NUMBER-LK123456";

    /// <summary>Bytes that start with the PDF signature, carry the marker and are otherwise random.</summary>
    public static byte[] Pdf(int size = 4096)
    {
        var header = Encoding.ASCII.GetBytes($"%PDF-1.7\n{PdfMarker}\n");
        var bytes = RandomNumberGenerator.GetBytes(size);
        header.CopyTo(bytes, 0);
        return bytes;
    }

    public static MultipartFormDataContent UploadForm(
        byte[] content, short? documentTypeId, string fileName = "passport.pdf", string contentType = "application/pdf")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent { { file, "file", fileName } };
        if (documentTypeId is { } typeId)
        {
            form.Add(new StringContent(typeId.ToString(CultureInfo.InvariantCulture)), "documentTypeId");
        }

        return form;
    }

    public static async Task<HttpResponseMessage> PostUploadAsync(
        HttpClient client, string token, byte[] content, short? documentTypeId, string fileName = "passport.pdf", string contentType = "application/pdf")
    {
        using var form = UploadForm(content, documentTypeId, fileName, contentType);
        return await client.PostAsync($"{PortalUrl}/{token}/documents", form);
    }

    public static async Task<DocumentResponse> UploadAsync(
        HttpClient client, string token, byte[] content, short documentTypeId, string fileName = "passport.pdf", string contentType = "application/pdf")
    {
        using var response = await PostUploadAsync(client, token, content, documentTypeId, fileName, contentType);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentResponse>())!;
    }

    /// <summary>Submits what the wizard saved; the request has no body.</summary>
    public static Task<HttpResponseMessage> PostSubmitAsync(HttpClient client, string token) =>
        client.PostAsync($"{PortalUrl}/{token}/submit", content: null);

    public static async Task<T> QueryAsync<T>(this ApiFactory factory, Func<HrDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<HrDbContext>());
    }

    public static Task<List<Document>> DocumentsOfAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.Documents.AsNoTracking().Where(document => document.CandidateId == candidateId).ToListAsync());

    public static Task<Candidate> CandidateAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.Candidates.AsNoTracking().SingleAsync(candidate => candidate.Id == id));

    public static Task<List<string>> AuditActionsAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking().Where(log => log.EntityId == candidateId)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).Select(log => log.Action).ToListAsync());

    /// <summary>Every file under the storage root, relative to it: what an upload added or a failure left behind.</summary>
    public static List<string> StoredFiles(this ApiFactory factory) => !Directory.Exists(factory.StoragePath)
        ? []
        : [.. Directory.GetFiles(factory.StoragePath, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    public static string StoredPath(this ApiFactory factory, string storageKey) => Path.Combine(factory.StoragePath, storageKey);

    /// <summary>Puts the link past its expiry. The expiry has no entity method that moves it backwards.</summary>
    public static Task ExpireLinkAsync(this ApiFactory factory, Guid candidateId) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE hr.candidates SET token_expires_at = now() - interval '1 minute' WHERE id = {candidateId}"));

    /// <summary>
    /// Moves an invited candidate to the given status through the entity's state machine: the details are filled and submitted,
    /// then the decision is taken. <c>PendingReview</c> and <c>Rejected</c> need a candidate whose invite asked for the review, so the
    /// flag is set on the row first (as the invite would have). <c>ContractReady</c> is reached without an agreement document
    /// (tests that need one submit through the portal). <c>ContractSigned</c> and <c>ReadyForActivation</c> are reached with the real triggers; no trigger leads to
    /// <c>Active</c> yet (slice 17): it is set through the private setter, the way the data migration leaves such rows.
    /// </summary>
    public static Task MoveToAsync(this ApiFactory factory, Guid id, CandidateStatus status) =>
        CandidatesApiTests.ChangeAsync(factory, id, candidate =>
        {
            if (status == CandidateStatus.Invited)
            {
                return;
            }

            var now = DateTimeOffset.UtcNow;
            if (status is CandidateStatus.PendingReview or CandidateStatus.Rejected)
            {
                typeof(Candidate).GetProperty(nameof(Candidate.RequireReviewBeforeContract))!.SetValue(candidate, true);
            }

            candidate.FillAndSubmit(now);
            switch (status)
            {
                case CandidateStatus.ContractReady:
                    candidate.AgreementGeneratedOnSubmit();
                    break;
                case CandidateStatus.Rejected:
                    candidate.Reject("Not suitable.");
                    break;
                case CandidateStatus.ContractSigned:
                    candidate.AgreementGeneratedOnSubmit();
                    candidate.SignAgreement();
                    break;
                case CandidateStatus.ReadyForActivation:
                    candidate.AgreementGeneratedOnSubmit();
                    candidate.SignAgreement();
                    candidate.CompleteInduction();
                    break;
                case CandidateStatus.Active:
                    candidate.SetStatus(status);
                    break;
            }
        });

    /// <summary>Sets the status of a candidate that has no way to it yet; see <see cref="MoveToAsync"/>.</summary>
    public static void SetStatus(this Candidate candidate, CandidateStatus status) =>
        typeof(Candidate).GetProperty(nameof(Candidate.Status))!.SetValue(candidate, status);

    /// <summary>A signed-in user who exists but does not have the Admin role.</summary>
    public static async Task<HttpClient> CreateStaffClientAsync(this ApiFactory factory)
    {
        var email = $"staff-{Guid.NewGuid():N}@coresuite.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.CreateAsync(new IdentityUser<Guid> { UserName = email, Email = email }, password)).Succeeded);
        }

        return await factory.CreateApiClientAsync(email, password);
    }

    /// <summary>Asserts a 403 problem response and returns its machine-readable <c>reason</c>.</summary>
    public static async Task<string?> ForbiddenReasonAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(403, problem.RootElement.GetProperty("status").GetInt32());
        return problem.RootElement.GetProperty("reason").GetString();
    }

    public static async Task AssertFieldErrorAsync(HttpResponseMessage response, HttpStatusCode status, string field, string message)
    {
        Assert.Equal(status, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(message, problem.RootElement.GetProperty("errors").GetProperty(field)[0].GetString());
    }
}
