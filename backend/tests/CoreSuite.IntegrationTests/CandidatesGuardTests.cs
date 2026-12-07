using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>What the candidate endpoints must refuse: bad input, unknown ids and a status that forbids the action.</summary>
[Collection(SharedApiDefinition.Name)]
public class CandidatesGuardTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<bool> ExistsAsync(string fullName)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<HrDbContext>().Candidates.AnyAsync(candidate => candidate.FullName == fullName);
    }

    [Theory]
    [InlineData("""{ "fullName": "", "email": "jane@example.com", "positionTitle": "Site Manager", "payRate": 25.5 }""", "fullName", "Preferred name is required.")]
    [InlineData("""{ "fullName": "   ", "email": "jane@example.com", "positionTitle": "Site Manager", "payRate": 25.5 }""", "fullName", "Preferred name is required.")]
    [InlineData("""{ "email": "jane@example.com", "positionTitle": "Site Manager", "payRate": 25.5 }""", "fullName", "Preferred name is required.")]
    [InlineData("""{ "fullName": "Jane Doe", "email": "", "positionTitle": "Site Manager", "payRate": 25.5 }""", "email", "Email is required.")]
    [InlineData("""{ "fullName": "Jane Doe", "email": null, "positionTitle": "Site Manager", "payRate": 25.5 }""", "email", "Email is required.")]
    [InlineData("""{ "fullName": "Jane Doe", "email": "not-an-email", "positionTitle": "Site Manager", "payRate": 25.5 }""", "email", "Email must be a valid email address.")]
    [InlineData("""{ "fullName": "Jane Doe", "email": "jane@example.com", "positionTitle": "", "payRate": 25.5 }""", "positionTitle", "Job role is required.")]
    [InlineData("""{ "fullName": "Jane Doe", "email": "jane@example.com", "payRate": 25.5 }""", "positionTitle", "Job role is required.")]
    public async Task Invalid_create_request_returns_400_naming_the_field(string body, string field, string message)
    {
        using var client = await AdminAsync();

        using var response = await client.PostAsync(CandidatesUrl, Json(body));

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, field, message);
    }

    [Fact]
    public async Task Over_long_fields_return_400_and_nothing_is_stored_or_emailed()
    {
        using var client = await AdminAsync();
        var fullName = new string('n', 201);
        var email = $"{new string('e', 320)}@example.com";

        using var response = await client.PostAsJsonAsync(
            CandidatesUrl, new { fullName, email, positionTitle = new string('t', 201), payRate = 25.5m, sendEmail = true });

        var errors = await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "fullName", "Preferred name must be at most 100 characters.");
        Assert.Equal("Email must be at most 320 characters.", errors.GetProperty("email")[0].GetString());
        Assert.Equal("Job role must be at most 200 characters.", errors.GetProperty("positionTitle")[0].GetString());
        Assert.False(await ExistsAsync(fullName));
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email);
    }

    [Fact]
    public async Task Fields_at_their_maximum_length_are_accepted()
    {
        using var client = await AdminAsync();
        var email = $"{new string('e', 320 - "@example.com".Length)}@example.com";

        using var response = await client.PostAsJsonAsync(
            CandidatesUrl, new { fullName = new string('n', 100), email, positionTitle = new string('t', 200), payRate = 25.5m, sendEmail = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(email, (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!.Candidate.Email);
    }

    [Fact]
    public async Task Unknown_status_filter_returns_400()
    {
        using var client = await AdminAsync();

        using var response = await client.GetAsync($"{CandidatesUrl}?status=Nonsense");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Unknown_id_returns_404_problem_details()
    {
        using var client = await AdminAsync();
        var unknown = Guid.NewGuid();

        using var get = await client.GetAsync($"{CandidatesUrl}/{unknown}");
        using var link = await client.PostAsJsonAsync($"{CandidatesUrl}/{unknown}/link", new { sendEmail = true });
        using var notAGuid = await client.GetAsync($"{CandidatesUrl}/not-a-guid");

        foreach (var response in new[] { get, link })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal("Candidate not found.", problem.RootElement.GetProperty("detail").GetString());
            Assert.False(problem.RootElement.TryGetProperty("errors", out _));
        }

        Assert.Equal(HttpStatusCode.NotFound, notAGuid.StatusCode);
    }

    [Theory]
    [InlineData(CandidateStatus.Submitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.Approved)]
    [InlineData(CandidateStatus.Rejected)]
    public async Task Regenerate_returns_409_when_the_candidate_can_no_longer_edit(CandidateStatus status)
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var created = await CreateAsync(client, email);
        await MoveToAsync(created.Candidate.Id, status);

        using var response = await client.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = true });

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "status", $"'RegenerateLink' is not allowed while the candidate is {status}.");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        var row = await db.Candidates.AsNoTracking().SingleAsync(candidate => candidate.Id == created.Candidate.Id);
        Assert.Equal(CandidateToken.Hash(TokenOf(created)), row.TokenHash);
        Assert.Equal(status, row.Status);
        // Refused means no audit row and no email.
        Assert.Equal(1, await db.AuditLogs.CountAsync(log => log.EntityId == created.Candidate.Id));
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email);
    }

    [Fact]
    public async Task Regenerate_is_allowed_again_after_changes_are_requested()
    {
        using var client = await AdminAsync();
        var created = await CreateAsync(client);
        await MoveToAsync(created.Candidate.Id, CandidateStatus.ChangesRequested);

        using var response = await client.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        Assert.Equal(CandidateStatus.ChangesRequested, link.Candidate.Status);
        Assert.NotEqual(TokenOf(created), TokenOf(link));
        var detail = await client.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}");
        Assert.Equal("Phone number is wrong.", detail!.ReviewNote);
    }

    [Fact]
    public async Task Regenerate_accepts_a_body_without_the_flag_and_does_not_email()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var created = await CreateAsync(client, email);

        using var response = await client.PostAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", Json("{}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!.EmailSent);
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email);
    }

    private Task MoveToAsync(Guid id, CandidateStatus status) => ChangeAsync(factory, id, candidate =>
    {
        candidate.FillAndSubmit(DateTimeOffset.UtcNow);
        if (status == CandidateStatus.Submitted)
        {
            return;
        }

        candidate.StartReview();
        switch (status)
        {
            case CandidateStatus.Approved:
                candidate.Approve();
                break;
            case CandidateStatus.Rejected:
                candidate.Reject("Not suitable.");
                break;
            case CandidateStatus.ChangesRequested:
                candidate.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
                break;
        }
    });

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> AssertFieldErrorAsync(HttpResponseMessage response, HttpStatusCode status, string field, string message)
    {
        Assert.Equal(status, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, problem.RootElement.GetProperty("status").GetInt32());
        var errors = problem.RootElement.GetProperty("errors").Clone();
        Assert.Equal(message, errors.GetProperty(field)[0].GetString());
        return errors;
    }
}
