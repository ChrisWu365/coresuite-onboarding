using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.HsPortalKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The quiz of an H&amp;S version: stored with it, checked on the way in, never changed afterwards.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsQuizTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string Quiz(params object[] questions) => JsonSerializer.Serialize(questions);

    private static object Question(string text = "Where is the exit?", string[]? options = null, int correct = 0) =>
        new { text, options = options ?? ["Left", "Right"], correctOptionIndex = correct };

    private async Task<(int Rows, int Versions, int Documents, int Audit, string Files)> SnapshotAsync()
    {
        var counts = await factory.QueryAsync(async db => (
            await db.HsDocuments.CountAsync(), await db.HsDocumentVersions.CountAsync(), await db.Documents.CountAsync(), await db.AuditLogs.CountAsync()));
        return (counts.Item1, counts.Item2, counts.Item3, counts.Item4, string.Join('|', factory.StoredFiles()));
    }

    [Fact]
    [Trait("AC", "AC-15.5")]
    [Trait("AC", "AC-15.10")]
    public async Task A_valid_quiz_is_stored_on_the_version_as_a_json_array_and_the_detail_returns_it_in_order()
    {
        using var admin = await AdminAsync();
        var quiz = Quiz(
            Question("  Where is the exit?  ", ["  Left ", "Right", "Behind"], 2),
            Question("Who do you call?", ["Supervisor", "Nobody"], 0),
            Question("When?", ["Now", "Later", "Never"], 1));

        using var response = await PostHsAsync(admin, Pdf(), "Quizzed", null, true, quiz: quiz);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        var detail = await GetDetailAsync(admin, created.Id);
        var stored = Assert.Single(detail.Versions).Quiz!;
        Assert.Equal(["Where is the exit?", "Who do you call?", "When?"], stored.Select(question => question.Text));
        Assert.Equal(["Left", "Right", "Behind"], stored[0].Options);
        Assert.Equal([2, 0, 1], stored.Select(question => question.CorrectOptionIndex));
        var raw = await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"SELECT quiz_questions::text AS \"Value\" FROM hr.hs_document_versions WHERE hs_document_id = {created.Id}").SingleAsync());
        using var json = JsonDocument.Parse(raw);
        Assert.Equal(JsonValueKind.Array, json.RootElement.ValueKind);
        Assert.Equal("Where is the exit?", json.RootElement[0].GetProperty("text").GetString());
        Assert.Equal(2, json.RootElement[0].GetProperty("correctOptionIndex").GetInt32());
        var row = Assert.Single(await factory.HsVersionsAsync(created.Id));
        Assert.Equal(3, row.Quiz!.Questions.Count);
    }

    [Fact]
    [Trait("AC", "AC-15.5")]
    public async Task A_published_version_carries_its_own_quiz_and_the_old_version_keeps_its_one()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var corrected = Quiz(Question("A?", ["x", "y"], 1), Question("B?", ["x", "y"], 1), Question("C?", ["x", "y"], 1));

        using var response = await PublishAsync(admin, created.Id, Pdf(), quiz: corrected);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var versions = (await GetDetailAsync(admin, created.Id)).Versions;
        Assert.Equal(["A?", "B?", "C?"], versions[0].Quiz!.Select(question => question.Text));
        Assert.Equal(["Question 1?", "Question 2?", "Question 3?"], versions[1].Quiz!.Select(question => question.Text));
    }

    public static TheoryData<string, string> InvalidQuizzes() => new()
    {
        { "{}", "The quiz must be a JSON array of questions, each with text, options and correctOptionIndex." },
        { "[{\"text\":", "The quiz must be a JSON array of questions, each with text, options and correctOptionIndex." },
        { "null", "The quiz must be a JSON array of questions, each with text, options and correctOptionIndex." },
        { "[]", "A quiz needs 3 to 5 questions." },
        { Quiz(Question(), Question()), "A quiz needs 3 to 5 questions." },
        { Quiz(Question(), Question(), Question(), Question(), Question(), Question()), "A quiz needs 3 to 5 questions." },
        { Quiz(Question(), Question(" "), Question()), "Question 2: the question text is required." },
        { Quiz(Question(), Question(), Question(new string('q', 501))), "Question 3: the question text must be at most 500 characters." },
        { Quiz(Question(), Question(options: ["only"]), Question()), "Question 2: needs 2 to 5 options." },
        { Quiz(Question(options: ["1", "2", "3", "4", "5", "6"]), Question(), Question()), "Question 1: needs 2 to 5 options." },
        { Quiz(Question(), Question(), Question(options: ["Yes", " "])), "Question 3: option 2 is required." },
        { Quiz(Question(options: [new string('o', 201), "b"]), Question(), Question()), "Question 1: option 1 must be at most 200 characters." },
        { Quiz(Question(), Question(options: ["Yes", "YES "]), Question()), "Question 2: the options must all be different." },
        { Quiz(Question(), Question(), Question(correct: 2)), "Question 3: choose exactly one correct option." },
        { Quiz(Question(), Question(correct: -1), Question()), "Question 2: choose exactly one correct option." },
        { "[{\"text\":\"A?\",\"options\":[\"x\",\"y\"]},{\"text\":\"B?\",\"options\":[\"x\",\"y\"],\"correctOptionIndex\":0},{\"text\":\"C?\",\"options\":[\"x\",\"y\"],\"correctOptionIndex\":0}]", "Question 1: choose exactly one correct option." },
    };

    [Theory]
    [MemberData(nameof(InvalidQuizzes))]
    [Trait("AC", "AC-15.6")]
    public async Task An_invalid_quiz_is_400_on_quiz_naming_the_problem_and_nothing_is_stored(string quiz, string message)
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var before = await SnapshotAsync();

        using var create = await PostHsAsync(admin, Pdf(), "Invalid quiz", quiz: quiz);
        using var publish = await PublishAsync(admin, created.Id, Pdf(), quiz: quiz);

        await AssertFieldErrorAsync(create, HttpStatusCode.BadRequest, "quiz", message);
        await AssertFieldErrorAsync(publish, HttpStatusCode.BadRequest, "quiz", message);
        Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(1, (await factory.HsRowAsync(created.Id)).CurrentVersion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("AC", "AC-15.7")]
    public async Task A_mandatory_document_without_a_quiz_is_400_quiz_required_on_create_and_publish(string? quiz)
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var before = await SnapshotAsync();

        using var create = await PostHsAsync(admin, Pdf(), "Mandatory", isMandatory: true, quiz: quiz ?? null);
        using var publish = await PublishAsync(admin, created.Id, Pdf(), quiz: quiz);

        await AssertFieldErrorAsync(create, HttpStatusCode.BadRequest, "quiz", "A mandatory document needs a quiz.");
        await AssertFieldErrorAsync(publish, HttpStatusCode.BadRequest, "quiz", "A mandatory document needs a quiz.");
        Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(1, (await factory.HsRowAsync(created.Id)).CurrentVersion);
    }

    [Fact]
    [Trait("AC", "AC-15.7")]
    public async Task A_document_that_is_not_mandatory_may_have_versions_without_a_quiz()
    {
        using var admin = await AdminAsync();

        using var create = await PostHsAsync(admin, Pdf(), "Optional", isMandatory: false, quiz: null);
        var created = (await create.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        using var blank = await PublishAsync(admin, created.Id, Pdf(), quiz: "  ");
        using var withQuiz = await PublishAsync(admin, created.Id, Pdf());

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, blank.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withQuiz.StatusCode);
        var versions = (await GetDetailAsync(admin, created.Id)).Versions;
        Assert.Equal([true, false, false], versions.Select(version => version.Quiz is not null));
    }

    [Fact]
    [Trait("AC", "AC-15.8")]
    public async Task No_endpoint_changes_the_quiz_or_the_file_of_a_published_version()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var url = $"{Url}/{created.Id}/versions";

        using var put = await admin.PutAsJsonAsync($"{url}/1", new { quiz = Quiz() });
        using var patch = await admin.PatchAsJsonAsync($"{url}/1", new { quiz = Quiz() });
        using var putDocument = await admin.PutAsJsonAsync($"{Url}/{created.Id}", new { quiz = Quiz() });
        using var delete = await admin.DeleteAsync($"{url}/1");

        Assert.All([put, patch, putDocument, delete], response => Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed));
        Assert.Equal(3, (await GetDetailAsync(admin, created.Id)).Versions[0].Quiz!.Count);
    }

    [Fact]
    [Trait("AC", "AC-15.9")]
    public async Task A_version_written_before_this_slice_has_no_quiz_and_is_a_pdf()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        // The row as the previous release wrote it: the new columns are left to the database.
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"""
            UPDATE hr.hs_document_versions SET quiz_questions = NULL, source_format = DEFAULT WHERE hs_document_id = {created.Id}
            """));

        var version = Assert.Single((await GetDetailAsync(admin, created.Id)).Versions);

        Assert.Equal(HsSourceFormat.Pdf, version.SourceFormat);
        Assert.Null(version.Quiz);
        var stored = Assert.Single(await factory.HsVersionsAsync(created.Id));
        Assert.Null(stored.Quiz);
    }

    [Fact]
    [Trait("AC", "AC-15.12")]
    public async Task The_employee_link_shows_no_quiz_questions_or_answers()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin, $"Portal quiz {Guid.NewGuid():N}");
        var employee = await factory.NewEmployeeAsync(admin);
        await AssignHsOkAsync(admin, created.Id, employee.Id);
        var token = await LinkTokenAsync(admin, employee.Id);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(PortalUrl(token));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Portal quiz", text, StringComparison.Ordinal);
        Assert.DoesNotContain("quiz", text.Replace("Portal quiz", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Question 1?", text, StringComparison.Ordinal);
        Assert.DoesNotContain("correctOptionIndex", text, StringComparison.Ordinal);
    }
}
