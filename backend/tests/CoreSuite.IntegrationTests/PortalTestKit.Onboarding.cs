using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the NZ onboarding wizard tests: valid step bodies, saving steps, filling a candidate, lock helper.</summary>
internal static partial class PortalTestKit
{
    public static readonly object ValidIdentity = new
    {
        legalFirstName = "Jane",
        legalMiddleName = "Quinn",
        legalLastName = "Doe",
        dateOfBirth = "1990-05-17",
        address = "1 Queen Street, Auckland",
        phone = "021 555 0100",
        emergencyContactName = "Alex Doe",
        emergencyContactRelationship = "Partner",
        emergencyContactPhone = "021 555 0199",
    };

    public static readonly object ValidRightToWork = new { status = "NzCitizen" };

    public static readonly object ValidTaxAndBank = new
    {
        irdNumber = "49-091-850",
        taxCode = "M",
        kiwiSaverStatus = "Enrolled",
        kiwiSaverRate = 3.5m,
        bankAccount = "12-3456-7890123-00",
    };

    public static readonly object ValidHealth = new
    {
        communicableIllness = new { yes = false },
        skinCondition = new { yes = false },
        allergies = new { yes = true, details = "Peanuts" },
        chillerFitness = new { yes = true },
        manualLifting = new { yes = true },
    };

    /// <summary>The route segment of each wizard step, in wizard order, with a body that saves.</summary>
    public static readonly (string Route, object Body)[] ValidSteps =
    [
        ("identity", ValidIdentity), ("right-to-work", ValidRightToWork), ("tax-and-bank", ValidTaxAndBank), ("health", ValidHealth),
    ];

    /// <summary>Marks a member to be left out by <see cref="Edit"/>.</summary>
    public static readonly object Missing = new();

    /// <summary>A copy of a valid step body with some members replaced (or, with <see cref="Missing"/>, removed).</summary>
    public static System.Text.Json.Nodes.JsonObject Edit(object template, params (string Key, object? Value)[] changes)
    {
        var body = JsonSerializer.SerializeToNode(template)!.AsObject();
        foreach (var (key, value) in changes)
        {
            if (ReferenceEquals(value, Missing))
            {
                body.Remove(key);
            }
            else
            {
                body[key] = JsonSerializer.SerializeToNode(value);
            }
        }

        return body;
    }

    public static Task<HttpResponseMessage> PutStepAsync(HttpClient client, string token, string step, object body) =>
        client.PutAsJsonAsync($"{PortalUrl}/{token}/{step}", body);

    /// <summary>Saves the four steps and uploads the proof of the right to work, as a candidate who finished the wizard would.</summary>
    public static async Task CompleteWizardAsync(HttpClient client, string token)
    {
        foreach (var (route, body) in ValidSteps)
        {
            using var saved = await PutStepAsync(client, token, route, body);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        await UploadAsync(client, token, Pdf(), DocumentTypeIds.RightToWork);
    }

    /// <summary>
    /// Fills the four wizard steps through the entity and adds the proof of the right to work as a row without a file,
    /// for tests that need a candidate able to submit but do not exercise the wizard. Call while the candidate is editable.
    /// </summary>
    public static async Task CompleteDetailsAsync(this ApiFactory factory, Guid id)
    {
        await CandidatesApiTests.ChangeAsync(factory, id, candidate => candidate.Fill(DateTimeOffset.UtcNow));
        await factory.QueryAsync(async db =>
        {
            db.Documents.Add(new Document
            {
                DocumentTypeId = DocumentTypeIds.RightToWork,
                CandidateId = id,
                OriginalFileName = "passport.pdf",
                ContentType = "application/pdf",
                SizeBytes = 1,
                StorageKey = $"tests/{Guid.NewGuid():N}",
            });
            return await db.SaveChangesAsync();
        });
    }

    /// <summary>
    /// Sends a request while another transaction holds <c>FOR KEY SHARE</c> on the row of the candidate and returns the
    /// response once it is released. KEY SHARE conflicts only with the handler's <c>FOR UPDATE</c>: the request's own UPDATE
    /// (no key change) and the foreign key of an inserted document would pass it, so only the handler's lock can make it wait.
    /// </summary>
    public static async Task<HttpResponseMessage> SendWhileKeyShareLockedAsync(
        this ApiFactory factory, Guid id, Func<Task<HttpResponseMessage>> send)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.candidates WHERE id = {id} FOR KEY SHARE");

        var request = send();
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The request finished while another transaction held the candidate's row lock.");
        }
        finally
        {
            // Always released, also when the assertion above fails: the database is shared by the collection.
            await transaction.CommitAsync();
        }

        return await request.WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>The stored text of the personal columns, as the database holds them (ciphertext for the encrypted ones).</summary>
    public sealed record RawColumns(
        string? Phone, string? LegalFirstName, string? WorkRightsStatus, string? VisaExpiryDate, string? IrdNumber, string? TaxCode,
        string? KiwiSaverStatus, string? KiwiSaverRate, string? BankAccount, string? HealthDeclarations, string? Address);

    public static Task<RawColumns> RawColumnsAsync(this ApiFactory factory, Guid id) => factory.QueryAsync(db => db.Database.SqlQuery<RawColumns>(
        $"""
        SELECT phone AS "Phone", legal_first_name AS "LegalFirstName", work_rights_status AS "WorkRightsStatus",
               visa_expiry_date AS "VisaExpiryDate", ird_number AS "IrdNumber", tax_code AS "TaxCode",
               kiwisaver_status AS "KiwiSaverStatus", kiwisaver_rate AS "KiwiSaverRate", bank_account AS "BankAccount",
               health_declarations AS "HealthDeclarations", address AS "Address"
        FROM hr.candidates WHERE id = {id}
        """).SingleAsync());

    /// <summary>
    /// Turns a stored candidate into a row from before the wizard: the six old details stay, every wizard column is emptied.
    /// Only columns change (raw SQL), never the status, which the entity's state machine has already moved.
    /// </summary>
    public static Task StripWizardDetailsAsync(this ApiFactory factory, Guid id) => factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
        $"""
        UPDATE hr.candidates SET legal_first_name = NULL, legal_middle_name = NULL, legal_last_name = NULL, work_rights_status = NULL,
            visa_expiry_date = NULL, ird_number = NULL, tax_code = NULL, kiwisaver_status = NULL, kiwisaver_rate = NULL,
            bank_account = NULL, health_declarations = NULL, pay_rate = NULL
        WHERE id = {id}
        """));

    /// <summary>
    /// Sets the stored visa expiry to a past day, as if the visa lapsed after the step was saved. The entity refuses a past
    /// date on save, so the private setter is used (the value is encrypted by the normal save).
    /// </summary>
    public static Task LapseVisaAsync(this ApiFactory factory, Guid id, DateOnly expiry) => CandidatesApiTests.ChangeAsync(
        factory, id, candidate => typeof(Candidate).GetProperty(nameof(Candidate.VisaExpiryDate))!.SetValue(candidate, expiry));
}
