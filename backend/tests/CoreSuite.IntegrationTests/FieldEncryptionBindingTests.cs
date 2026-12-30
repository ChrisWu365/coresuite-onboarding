using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Every encrypted value is bound to the row and column it is stored in. Someone who can write to the database
/// but does not hold the key must not be able to move a value somewhere else and have it accepted.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class FieldEncryptionBindingTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<string> RawEmailAsync(Guid id) => factory.QueryAsync(db => db.Database
        .SqlQuery<string>($"""SELECT email AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync());

    private Task<int> SetRawEmailAsync(Guid id, string ciphertext) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE hr.candidates SET email = {ciphertext} WHERE id = {id}"));

    [Fact]
    public async Task A_ciphertext_copied_to_another_row_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var victim = (await CreateAsync(admin)).Candidate;
        var other = (await CreateAsync(admin)).Candidate;
        var original = await RawEmailAsync(victim.Id);
        var foreign = await RawEmailAsync(other.Id);

        await SetRawEmailAsync(victim.Id, foreign);
        try
        {
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.CandidateAsync(victim.Id));
            using var response = await admin.GetAsync($"{CandidatesUrl}/{victim.Id}");
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.DoesNotContain(other.Email, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            // The database is shared: put the row back so the list endpoint keeps working for the other tests.
            await SetRawEmailAsync(victim.Id, original);
        }

        // The untouched row and the restored row both read normally.
        Assert.Equal(other.Email, (await factory.CandidateAsync(other.Id)).Email);
        Assert.Equal(victim.Email, (await factory.CandidateAsync(victim.Id)).Email);
    }

    [Fact]
    public async Task A_ciphertext_copied_to_another_column_of_the_same_row_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var candidate = (await CreateAsync(admin)).Candidate;
        await ChangeAsync(factory, candidate.Id, row => row.FillAndSubmit(DateTimeOffset.UtcNow));
        var id = candidate.Id;
        var originalPhone = await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT phone AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync());

        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.candidates SET phone = address WHERE id = {id}"));
        try
        {
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.CandidateAsync(id));
        }
        finally
        {
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.candidates SET phone = {originalPhone} WHERE id = {id}"));
        }

        Assert.Equal(Submission.Phone, (await factory.CandidateAsync(id)).Phone);
    }

    [Fact]
    [Trait("AC", "AC-63.4")]
    public async Task Every_history_column_is_either_on_the_plain_text_list_or_a_ciphertext_column()
    {
        var properties = await factory.QueryAsync(db => Task.FromResult(db.Model.FindEntityType(typeof(AuditLog))!.GetProperties()
            .Select(property => (property.Name, Column: property.GetColumnName(), Shadow: property.IsShadowProperty()))
            .ToList()));

        // FixedReason is the column reason: only texts that hold no personal data (AuditReasons).
        Assert.Equal(
            ["Action", "Actor", "EntityId", "EntityType", "FixedReason", "FromStatus", "Id", "OccurredAt", "ToStatus"],
            properties.Where(property => !property.Shadow).Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["reason_encrypted", "tenant_id"],
            properties.Where(property => property.Shadow).Select(property => property.Column).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Saving_another_change_does_not_rewrite_an_unchanged_ciphertext()
    {
        using var admin = await AdminAsync();
        var candidate = (await CreateAsync(admin)).Candidate;
        var before = await RawEmailAsync(candidate.Id);

        using var regenerated = await admin.PostAsJsonAsync($"{CandidatesUrl}/{candidate.Id}/link", new { sendEmail = false });

        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        Assert.Equal(before, await RawEmailAsync(candidate.Id));
    }

    [Fact]
    public async Task A_changed_value_gets_a_new_ciphertext_and_a_cleared_value_becomes_null()
    {
        using var admin = await AdminAsync();
        var candidate = (await CreateAsync(admin, requireReview: true)).Candidate;
        var id = candidate.Id;
        Task<string?> RawReviewedPhoneAsync() => factory.QueryAsync(db => db.Database
            .SqlQuery<string?>($"""SELECT phone AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync());

        Assert.Null(await RawReviewedPhoneAsync());
        await ChangeAsync(factory, id, row => row.FillAndSubmit(DateTimeOffset.UtcNow));
        var first = await RawReviewedPhoneAsync();
        await ChangeAsync(factory, id, row =>
        {
            row.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
            row.FillAndSubmit(DateTimeOffset.UtcNow, "021 555 0111");
        });
        var second = await RawReviewedPhoneAsync();

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
        Assert.DoesNotContain("021", second);
        Assert.Equal("021 555 0111", (await factory.CandidateAsync(id)).Phone);
    }

    [Fact]
    public async Task Every_candidate_column_is_either_on_the_plain_text_list_or_a_ciphertext_column()
    {
        var properties = await factory.QueryAsync(db => Task.FromResult(db.Model.FindEntityType(typeof(Candidate))!.GetProperties()
            .Select(property => (property.Name, Column: property.GetColumnName(), Shadow: property.IsShadowProperty(), Type: property.ClrType))
            .ToList()));

        // The complete list of candidate columns stored as plain text. A new personal field must not be added
        // here: list it in Candidate.ProtectedFields and ignore the property in CandidateConfiguration instead.
        // ClosingOutcome, WithdrewOn and WithdrewBy (slice 49) are process facts like Status and hold no personal detail.
        // The unmet condition of a closing and the note HR types (ReviewNote, slice 63) do, so they are encrypted below.
        Assert.Equal(
            [
                "ClosingOutcome", "ContractTemplateVersionId", "ConvertedEmployeeId", "CreatedAt", "CreatedBy", "FullName", "Id", "PayRate",
                "PositionTitle", "RequireReviewBeforeContract", "StartDate", "Status", "SubmittedAt", "TokenExpiresAt", "TokenHash",
                "UpdatedAt", "UpdatedBy", "WithdrewBy", "WithdrewOn",
            ],
            properties.Where(property => !property.Shadow).Select(property => property.Name).Order(StringComparer.Ordinal));

        // Every other column is a text shadow property that only FieldEncryptionInterceptor writes.
        var encrypted = properties.Where(property => property.Shadow && property.Name is not ("email_fingerprint" or "TenantId")).ToList();
        Assert.Equal(
            [
                "address", "bank_account", "date_of_birth", "email", "emergency_contact_name", "emergency_contact_phone",
                "emergency_contact_relationship", "health_declarations", "ird_number", "kiwisaver_rate", "kiwisaver_status",
                "legal_first_name", "legal_last_name", "legal_middle_name", "phone", "review_note_encrypted", "tax_code", "unmet_condition", "visa_expiry_date", "work_rights_status",
            ],
            encrypted.Select(property => property.Column).Order(StringComparer.Ordinal));

        // The one other shadow column is the blind index of the email (AC-03.33): a plain string, written by the same interceptor.
        var blindIndex = Assert.Single(properties, property => property.Shadow && property.Name == "email_fingerprint");
        // The tenant column (slice 39) is the other plain shadow column: an id, written by Finbuckle and never personal data.
        var tenantColumn = Assert.Single(properties, property => property.Shadow && property.Name == "TenantId");
        Assert.Equal(("tenant_id", typeof(string)), (tenantColumn.Column, tenantColumn.Type));
        Assert.Equal(typeof(string), blindIndex.Type);
        Assert.All(encrypted, property =>
        {
            Assert.Equal($"{property.Column}_ciphertext", property.Name);
            Assert.Equal(typeof(string), property.Type);
        });

        // No public property of the entity is left out of both lists by accident: each one is a plain column,
        // an encrypted column, or one of the computed properties.
        var accountedFor = properties.Where(property => !property.Shadow).Select(property => property.Name)
            .Concat(encrypted.Select(property => property.Column.Replace("_encrypted", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal)))
            .Append(nameof(Candidate.IsEditableByCandidate).ToUpperInvariant())
            .Append(nameof(Candidate.NeedsReview).ToUpperInvariant())
            .Append(nameof(Candidate.LegalFullName).ToUpperInvariant())
            .Append(nameof(Candidate.ClosesWithReason).ToUpperInvariant())
            .Append(nameof(Candidate.ClosesWithOutcome).ToUpperInvariant())
            .Select(name => name.ToUpperInvariant())
            .ToHashSet();
        Assert.All(typeof(Candidate).GetProperties(), property => Assert.Contains(property.Name.ToUpperInvariant(), accountedFor));
    }

    [Fact]
    [Trait("AC", "AC-26.3")]
    public async Task Every_employee_column_is_either_on_the_plain_text_list_or_a_ciphertext_column()
    {
        var properties = await factory.QueryAsync(db => Task.FromResult(db.Model.FindEntityType(typeof(Employee))!.GetProperties()
            .Select(property => (property.Name, Column: property.GetColumnName(), Shadow: property.IsShadowProperty(), Type: property.ClrType))
            .ToList()));

        // The complete list of employee columns stored as plain text. A new personal field must not be added
        // here: list it in Employee.ProtectedFields and ignore the property in EmployeeConfiguration instead. Version is PostgreSQL's xmin, not a column of ours.
        Assert.Equal(
            ["CandidateId", "CreatedAt", "CreatedBy", "EndDate", "FullName", "Id", "LifecycleStatus", "OffboardingDate", "PositionTitle", "PreviousEmployeeId", "StartDate", "StatusBeforeOffboarding", "UpdatedAt", "UpdatedBy", "Version"],
            properties.Where(property => !property.Shadow).Select(property => property.Name).Order(StringComparer.Ordinal));

        // Every other column is a text shadow property that only FieldEncryptionInterceptor writes.
        var encrypted = properties.Where(property => property.Shadow && property.Name is not ("email_fingerprint" or "TenantId")).ToList();
        Assert.Equal(
            [
                "address", "bank_account", "date_of_birth", "email", "emergency_contact_name", "emergency_contact_phone",
                "emergency_contact_relationship", "ird_number", "kiwisaver_rate", "kiwisaver_status", "offboarding_notes", "phone",
                "tax_code", "visa_expiry_date", "work_rights_status",
            ],
            encrypted.Select(property => property.Column).Order(StringComparer.Ordinal));

        // The one other shadow column is the blind index of the email (AC-03.33): a plain string, written by the same interceptor.
        var blindIndex = Assert.Single(properties, property => property.Shadow && property.Name == "email_fingerprint");
        // The tenant column (slice 39) is the other plain shadow column: an id, written by Finbuckle and never personal data.
        var tenantColumn = Assert.Single(properties, property => property.Shadow && property.Name == "TenantId");
        Assert.Equal(("tenant_id", typeof(string)), (tenantColumn.Column, tenantColumn.Type));
        Assert.Equal(typeof(string), blindIndex.Type);
        Assert.All(encrypted, property =>
        {
            Assert.Equal($"{property.Column}_ciphertext", property.Name);
            Assert.Equal(typeof(string), property.Type);
        });

        // No public property of the entity is left out of both lists by accident.
        var accountedFor = properties.Where(property => !property.Shadow).Select(property => property.Name)
            .Concat(encrypted.Select(property => property.Column.Replace("_", string.Empty, StringComparison.Ordinal)))
            .Select(name => name.ToUpperInvariant())
            .ToHashSet();
        Assert.All(typeof(Employee).GetProperties(), property => Assert.Contains(property.Name.ToUpperInvariant(), accountedFor));
    }
}
