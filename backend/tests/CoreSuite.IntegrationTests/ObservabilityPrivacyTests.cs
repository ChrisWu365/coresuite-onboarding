using System.Net;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Logging;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>AC-18.9: the whole candidate journey and a failed sign-in leave no personal value in any log entry.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class ObservabilityPrivacyTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-18.9")]
    [Trait("AC", "AC-56.8")]
    public async Task No_log_entry_of_the_full_journey_holds_a_token_name_address_phone_ird_bank_account_or_health_text()
    {
        var email = $"privacy-{Guid.NewGuid():N}@example.com";
        // On before the admin signs in, so the sign-in and the token exchange are captured too.
        using var capture = factory.Logs.Start();
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var browser = factory.CreateBrowser();

        // Invite, wizard, submit, signing, induction and activation, all through the real endpoints.
        var (employee, candidateId, token) = await factory.ActivateWorkerAsync(admin, email);
        await factory.DrainOutboxAsync();
        // Slice 56, AC-56.8: HR records a visa; its expiry date must not reach a log.
        await admin.RecordAsync(employee.Id, "WorkVisa", new DateOnly(2031, 7, 23));
        using var wrong = await OAuthFlow.PostLoginAsync(browser, new Uri("/account/login", UriKind.Relative), ApiFactory.AdminEmail, "Wrong-Password1!");
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        // Portal reads with a dead link and a spent one write rejection entries, which must not echo the token either.
        using var anonymous = factory.CreateClient();
        using var stale = await anonymous.GetAsync($"/api/public/candidates/{token}/agreement");

        // A forced error path: a stored file that fails decryption makes the exception handler log an exception, whose
        // text (and the entry's structured values) must name no personal value either.
        var failingEmail = $"failing-{Guid.NewGuid():N}@example.com";
        var failing = await CreateAsync(admin, email: failingEmail);
        var failingToken = TokenOf(failing);
        var document = await UploadAsync(anonymous, failingToken, Pdf(), DocumentTypeIds.IdDocs);
        var path = factory.StoredPath(Assert.Single(await factory.DocumentsOfAsync(failing.Candidate.Id)).StorageKey);
        var bytes = await File.ReadAllBytesAsync(path);
        bytes[^1] ^= 0xFF;
        await File.WriteAllBytesAsync(path, bytes);
        using var broken = await admin.GetAsync($"{DocumentsUrl}/{document.Id}/content");
        Assert.Equal(HttpStatusCode.InternalServerError, broken.StatusCode);

        var forbidden = new (string Label, string Value)[]
        {
            ("portal token", token),
            ("candidate email", email),
            ("second candidate token", failingToken),
            ("second candidate email", failingEmail),
            ("admin email", ApiFactory.AdminEmail),
            ("first name", "Jane"),
            ("middle name", "Quinn"),
            ("last name", "Doe"),
            ("employee name", employee.FullName),
            ("phone", "021 555 0100"),
            ("emergency phone", "021 555 0199"),
            ("emergency contact", "Alex"),
            ("address", "Queen Street"),
            ("IRD number", "49-091-850"),
            ("IRD digits", "49091850"),
            ("bank account", "12-3456-7890123-00"),
            ("bank digits", "7890123"),
            ("health text", "Peanuts"),
            ("visa expiry", "2031-07-23"),
        };
        var entries = factory.Logs.Entries.ToList();
        Assert.NotEmpty(entries);
        Assert.Contains(entries, entry => entry.Exception is not null);
        foreach (var entry in entries)
        {
            foreach (var (label, value) in forbidden)
            {
                Assert.False(
                    entry.AllText.Contains(value, StringComparison.Ordinal),
                    $"The {label} appears in a {entry.Level} entry of {entry.Category}: {entry.Message}");
            }
        }

        // Records are named by id only: the journey did log something about the candidate, and it carries no value above.
        Assert.Equal(HttpStatusCode.Forbidden, stale.StatusCode);
        Assert.Contains(entries, entry => entry.Level >= LogLevel.Warning);
        Assert.NotEqual(Guid.Empty, candidateId);
    }

    [Fact]
    [Trait("AC", "AC-52.11")]
    public async Task No_log_entry_of_a_list_search_holds_the_name_or_email_searched_for()
    {
        var name = $"Searched{Guid.NewGuid():N}";
        var email = $"searched-{Guid.NewGuid():N}@example.com";
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var capture = factory.Logs.Start();

        foreach (var list in new[] { PagedListKit.Candidates, PagedListKit.Employees })
        {
            foreach (var text in new[] { name, email })
            {
                using var found = await admin.GetAsync($"{list}?search={Uri.EscapeDataString(text)}");
                Assert.Equal(HttpStatusCode.OK, found.StatusCode);
            }

            using var refused = await admin.GetAsync($"{list}?search={name}{new string('a', 255)}");
            // A failed read logs an exception, which must not carry the query either.
            factory.Faults.Table = list.EndsWith("employees", StringComparison.Ordinal) ? "employees" : "candidates";
            try
            {
                using var failed = await admin.GetAsync($"{list}?search={Uri.EscapeDataString(email)}&sort=Name");
                Assert.False(failed.IsSuccessStatusCode);
            }
            finally
            {
                factory.Faults.Table = null;
            }
        }

        var entries = factory.Logs.Entries.ToList();
        Assert.Contains(entries, entry => entry.Exception is not null);
        foreach (var value in new[] { name, email, Uri.EscapeDataString(email) })
        {
            Assert.DoesNotContain(entries, entry => entry.AllText.Contains(value, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    [Trait("AC", "AC-59.12")]
    [Trait("AC", "AC-59.10")]
    public async Task No_log_entry_of_the_global_search_holds_the_name_or_email_searched_for()
    {
        var name = $"Sought{Guid.NewGuid():N}";
        var email = $"sought-{Guid.NewGuid():N}@example.com";
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var capture = factory.Logs.Start();

        foreach (var text in new[] { name, email })
        {
            using var found = await admin.GetAsync(SearchKit.UrlFor(text));
            Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        }

        using var refused = await admin.GetAsync(SearchKit.UrlFor($"{name}{new string('a', 255)}"));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        factory.Faults.Table = "employees";
        try
        {
            using var failed = await admin.GetAsync(SearchKit.UrlFor(email));
            Assert.False(failed.IsSuccessStatusCode, $"The failing table answered {(int)failed.StatusCode}.");
        }
        finally
        {
            factory.Faults.Table = null;
        }

        var entries = factory.Logs.Entries.ToList();
        Assert.Contains(entries, entry => entry.Exception is not null);
        foreach (var value in new[] { name, email, Uri.EscapeDataString(email) })
        {
            Assert.DoesNotContain(entries, entry => entry.AllText.Contains(value, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    [Trait("AC", "AC-54.19")]
    public async Task No_log_entry_of_an_import_holds_a_value_heading_or_file_name()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var person = new ImportPerson
        {
            Phone = "021 808 7070",
            Born = "1981-03-07",
            Address = "3 Unlogged Road",
            ContactName = "Unlogged Contact",
            Site = "Unlogged Yard",
        };
        var bad = EmployeeImportKit.Book(person, person with { Start = "unlogged-date" });
        using var capture = factory.Logs.Start();

        var preview = await EmployeeImportKit.PreviewOkAsync(admin, bad);
        using var refused = await EmployeeImportKit.PostImportAsync(admin, bad, preview.PreviewHash);
        using var stale = await EmployeeImportKit.PostImportAsync(admin, EmployeeImportKit.Book(person), preview.PreviewHash);
        await EmployeeImportKit.ImportOkAsync(admin, EmployeeImportKit.Book(person));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var entries = factory.Logs.Entries.ToList();
        Assert.Contains(entries, entry => entry.Message.Contains("Imported 1 employees", StringComparison.Ordinal));
        foreach (var value in new[] { person.Name!, person.Email!, "021 808 7070", "Unlogged", "unlogged-date", "1981-03-07", "people.xlsx", "Full name" })
        {
            Assert.DoesNotContain(entries, entry => entry.AllText.Contains(value, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [Trait("AC", "AC-61.3")]
    [InlineData("api/public/candidates")]
    [InlineData("api/public/hs")]
    public async Task No_log_entry_of_a_portal_request_during_a_busy_database_holds_the_link_token(string area)
    {
        var token = LinkToken.Generate();
        using var client = factory.CreateClient();
        using var capture = factory.Logs.Start();
        factory.Faults.Table = "tenant_of_portal_link";
        try
        {
            using var busy = await client.GetAsync($"/{area}/{token}");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
        }
        finally
        {
            factory.Faults.Table = null;
        }

        var entries = factory.Logs.Entries.ToList();
        var entry = Assert.Single(entries, entry => entry.Values.ContainsKey("SqlState"));
        Assert.Contains("Controller", entry.Values["Endpoint"], StringComparison.Ordinal);
        Assert.DoesNotContain(entries, item => item.AllText.Contains(token, StringComparison.Ordinal));
    }
}
