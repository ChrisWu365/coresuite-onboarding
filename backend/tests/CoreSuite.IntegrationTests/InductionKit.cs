using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the H&amp;S induction tests (Slice 16): a candidate at step 3, its answers, and the requests.</summary>
internal static class InductionKit
{
    public static string InductionUrl(string token) => $"{PortalUrl}/{token}/induction";

    public static string QuizUrl(string token, Guid versionId) => $"{InductionUrl(token)}/{versionId}/quiz";

    public static string ReadUrl(string token, Guid versionId) => $"{InductionUrl(token)}/{versionId}/read";

    public static string PdfUrl(string token, Guid versionId) => $"{InductionUrl(token)}/{versionId}/pdf";

    public static string SignInductionUrl(string token) => $"{InductionUrl(token)}/sign";

    public static string AcknowledgementUrl(string token) => $"{PortalUrl}/{token}/hs-acknowledgement/signed";

    /// <summary>The shared database holds every other test's mandatory documents too, so a test names its own by a unique title.</summary>
    public static string NewTitle() => $"Induction {Guid.NewGuid():N}";

    /// <summary>A candidate who has signed the agreement (<c>ContractSigned</c>): the invite locked every active mandatory document then.</summary>
    public static async Task<(Guid Id, string Token)> ContractSignedAsync(this ApiFactory factory, HttpClient admin, string? email = null)
    {
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false, email);
        using var anonymous = factory.CreateClient();
        using var submitted = await PostSubmitAsync(anonymous, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        (await factory.SignOkAsync(token, await factory.LegalNameAsync(id))).Dispose();
        return (id, token);
    }

    public static async Task<InductionResponse> GetInductionAsync(this HttpClient client, string token)
    {
        using var response = await client.GetAsync(InductionUrl(token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<InductionResponse>())!;
    }

    public static Task<HttpResponseMessage> PostQuizAsync(this HttpClient client, string token, Guid versionId, params int[] answers) =>
        client.PostAsJsonAsync(QuizUrl(token, versionId), new { answers });

    public static async Task<HttpResponseMessage> PostSignInductionAsync(
        this HttpClient client, string token, object body, string ip = Ip, string userAgent = "TestAgent/1.0")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignInductionUrl(token)) { Content = JsonContent.Create(body) };
        request.Headers.Add(ClientAddressFilter.RemoteIpHeader, ip);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        return await client.SendAsync(request);
    }

    public static object TypedDeclaration(string name, bool accepted = true) => new { declarationAccepted = accepted, typedSignature = name };

    public static object DrawnDeclaration() => new
    {
        declarationAccepted = true,
        drawnSignaturePng = Convert.ToBase64String(PngKit.Png(120, 50, stroke: true)),
    };

    /// <summary>The stored quiz of a version, read from the database: the test knows the answers the portal never shows.</summary>
    public static Task<HsQuiz?> QuizOfAsync(this ApiFactory factory, Guid versionId) =>
        factory.QueryAsync(async db => (await db.HsDocumentVersions.AsNoTracking().SingleAsync(row => row.Id == versionId)).Quiz);

    public static async Task<int[]> CorrectAnswersAsync(this ApiFactory factory, Guid versionId) =>
        [.. (await factory.QuizOfAsync(versionId))!.Questions.Select(question => question.CorrectOptionIndex)];

    /// <summary>A full answer with every question wrong except the ones in <paramref name="rightQuestionNumbers"/> (numbered from 1).</summary>
    public static async Task<int[]> AnswersWithOnlyAsync(this ApiFactory factory, Guid versionId, params int[] rightQuestionNumbers)
    {
        var quiz = (await factory.QuizOfAsync(versionId))!;
        return [.. quiz.Questions.Select((question, index) => rightQuestionNumbers.Contains(index + 1)
            ? question.CorrectOptionIndex
            : (question.CorrectOptionIndex + 1) % question.Options.Count)];
    }

    /// <summary>Completes one item the way the candidate does: passes its quiz, or confirms the read when it has none.</summary>
    public static async Task CompleteItemAsync(this ApiFactory factory, HttpClient client, string token, InductionItem item)
    {
        using var response = item.HasQuiz
            ? await client.PostQuizAsync(token, item.VersionId, await factory.CorrectAnswersAsync(item.VersionId))
            : await client.PostAsync(ReadUrl(token, item.VersionId), null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Completes every locked version (whatever other tests have published) and returns the induction afterwards.</summary>
    public static async Task<InductionResponse> CompleteAllAsync(this ApiFactory factory, HttpClient client, string token)
    {
        foreach (var item in (await client.GetInductionAsync(token)).Items.Where(item => !item.Completed))
        {
            await factory.CompleteItemAsync(client, token, item);
        }

        var induction = await client.GetInductionAsync(token);
        Assert.True(induction.AllCompleted);
        return induction;
    }

    /// <summary>Signs the declaration with a typed signature; the candidate has completed every version first.</summary>
    public static async Task<HttpResponseMessage> SignInductionOkAsync(this ApiFactory factory, string token, Guid id)
    {
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);
        var response = await client.PostSignInductionAsync(token, TypedDeclaration(await factory.LegalNameAsync(id)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    /// <summary>A candidate who has finished the whole portal: <c>ReadyForActivation</c> through the real endpoints.</summary>
    public static async Task<(Guid Id, string Token)> InductedAsync(this ApiFactory factory, HttpClient admin)
    {
        var (id, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        return (id, token);
    }

    public static async Task<HsDocumentResponse> MandatoryDocumentAsync(HttpClient admin, string title, string? quiz = DefaultQuiz, byte[]? pdf = null)
    {
        using var response = await PostHsAsync(admin, pdf ?? Pdf(), title, quiz: quiz);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
    }

    /// <summary>Makes one version a version without a quiz, as the ones published before Slice 15 are (versions are immutable through the API).</summary>
    public static Task RemoveQuizAsync(this ApiFactory factory, Guid hsDocumentId) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE hr.hs_document_versions SET quiz_questions = NULL WHERE hs_document_id = {hsDocumentId}"));

    /// <summary>Deletes the candidate's locked rows: the candidate then has no H&amp;S documents assigned (AC-16.9).</summary>
    public static Task UnlockAllAsync(this ApiFactory factory, Guid candidateId) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"DELETE FROM hr.candidate_hs_versions WHERE candidate_id = {candidateId}"));

    public static Task<List<CandidateHsVersion>> LockedRowsAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.CandidateHsVersions.AsNoTracking().Where(row => row.CandidateId == candidateId).ToListAsync());

    public static Task<HsInduction?> InductionRowAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.HsInductions.AsNoTracking().SingleOrDefaultAsync(row => row.CandidateId == candidateId));

    public static Task<int> InductionCountAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.HsInductions.CountAsync(row => row.CandidateId == candidateId));
}

internal static class InductionLockKit
{
    /// <summary>
    /// Holds <c>FOR UPDATE</c> on the candidate's row from a second connection and proves the request waits. A request that
    /// only writes other tables (a quiz answer) is held back by nothing but its own <c>FOR UPDATE</c>, so this lock is the one that shows it.
    /// </summary>
    public static async Task<T> SendWhileCandidateLockedAsync<T>(
        this ApiFactory factory, Guid id, Func<Task<T>> send)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.candidates WHERE id = {id} FOR UPDATE");

        var request = send();
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The work finished while another transaction held the candidate's row lock.");
        }
        finally
        {
            // Always released, also when the assertion above fails: the database is shared by the collection.
            await transaction.CommitAsync();
        }

        return await request.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
