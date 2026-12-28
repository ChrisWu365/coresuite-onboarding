using CoreSuite.Modules.Hr.Features.Employees.Import;
using CoreSuite.UnitTests;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeImportKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the preview says about each row, and that it saves nothing.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeImportPreviewTests(ApiFactory factory)
{
    private static readonly string[] Hidden = ["021 999 1111", "1990-11-02", "Hidden Road", "Hidden Contact", "027 999 2222", "Hidden Cousin"];

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static List<(ImportColumn?, string)> Errors(EmployeeImportRow row) =>
        [.. row.Problems.Where(problem => !problem.IsWarning).Select(problem => (problem.Column, problem.Message))];

    [Fact]
    [Trait("AC", "AC-54.7"), Trait("AC", "AC-54.8")]
    public async Task Every_error_of_a_row_is_listed_with_its_column_and_row_number()
    {
        using var admin = await AdminAsync();
        var tomorrow = NzToday().AddDays(1);
        var file = Book(
            new ImportPerson { Name = null, Email = "not-an-address", Position = null, Start = $"{tomorrow:yyyy-MM-dd}", SiteStart = "2024-05-13" },
            new ImportPerson { Email = null, Start = "1949-12-31", Born = $"{tomorrow:yyyy-MM-dd}", Phone = new string('1', 51) },
            new ImportPerson { Start = null, Site = new string('s', 201) });

        var preview = await PreviewOkAsync(admin, file);

        Assert.Equal((0, 0, 3), (preview.ToImport, preview.Skipped, preview.WithErrors));
        Assert.Equal([2, 3, 4], preview.Rows.Select(row => row.RowNumber));
        Assert.All(preview.Rows, row => Assert.Equal(ImportOutcome.Error, row.Outcome));
        Assert.Equal(
            [
                (ImportColumn.FullName, "Full name is required."),
                (ImportColumn.Email, "Email must be a valid email address."),
                (ImportColumn.PositionTitle, "Position title is required."),
                (ImportColumn.StartDate, "This person has not started yet: invite them as a candidate."),
                (ImportColumn.SiteStartDate, "Site start date has no site: fill in the site or remove the date."),
            ],
            Errors(preview.Rows[0]));
        Assert.Equal(
            [ImportColumn.Email, ImportColumn.StartDate, ImportColumn.Phone, ImportColumn.DateOfBirth],
            Errors(preview.Rows[1]).Select(error => error.Item1!.Value).Order());
        Assert.Contains((ImportColumn.StartDate, "Start date must not be before 1950."), Errors(preview.Rows[1]));
        Assert.Equal(
            [(ImportColumn.StartDate, "Start date is required."), (ImportColumn.SiteName, "Site must be at most 200 characters.")],
            Errors(preview.Rows[2]));
    }

    [Fact]
    [Trait("AC", "AC-54.7")]
    public async Task A_site_start_date_must_lie_between_the_start_date_and_today()
    {
        using var admin = await AdminAsync();
        var file = Book(
            new ImportPerson { Site = Unique("Yard"), SiteStart = "2024-05-12" },
            new ImportPerson { Site = Unique("Yard"), SiteStart = $"{NzToday().AddDays(1):yyyy-MM-dd}" },
            new ImportPerson { Start = $"{NzToday():yyyy-MM-dd}", Site = Unique("Yard"), SiteStart = $"{NzToday():yyyy-MM-dd}" });

        var preview = await PreviewOkAsync(admin, file);

        Assert.Equal([(ImportColumn.SiteStartDate, "Site start date is before the start date.")], Errors(preview.Rows[0]));
        Assert.Equal([(ImportColumn.SiteStartDate, "Site start date is after today.")], Errors(preview.Rows[1]));
        Assert.Equal(ImportOutcome.Import, preview.Rows[2].Outcome);
    }

    // A format problem leaves the value null: no second "is required" for the same cell, and the message never repeats the cell.
    [Fact]
    [Trait("AC", "AC-54.8")]
    public async Task An_unreadable_value_is_one_error_that_does_not_repeat_it()
    {
        using var admin = await AdminAsync();
        var file = Book(new ImportPerson { Start = "31/02/2020", Born = "born-in-1999" });
        var cells = new ImportPerson().Cells;
        var withError = ImportWorkbooks.Book(
            ImportWorkbooks.Row(1, Headings)
            + $"<row r=\"2\">{ImportWorkbooks.Text("A2", cells[0]!)}<c r=\"B2\" t=\"e\"><v>#REF!</v></c>{ImportWorkbooks.Text("C2", "Cleaner")}{ImportWorkbooks.Text("D2", "2024-05-13")}</row>");

        var dates = Assert.Single((await PreviewOkAsync(admin, file)).Rows);
        var cell = Assert.Single((await PreviewOkAsync(admin, withError)).Rows);

        Assert.Equal([ImportColumn.StartDate, ImportColumn.DateOfBirth], Errors(dates).Select(error => error.Item1!.Value));
        Assert.DoesNotContain(dates.Problems, problem => problem.Message.Contains("1999") || problem.Message.Contains("31/02"));
        Assert.Equal([(ImportColumn.Email, "Email holds an Excel error. Correct the cell.")], Errors(cell));
    }

    [Fact]
    [Trait("AC", "AC-54.9")]
    public async Task A_phone_stored_as_a_number_is_a_warning_and_the_row_is_still_imported()
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson();
        var file = ImportWorkbooks.Book(
            ImportWorkbooks.Row(1, Headings)
            + ImportWorkbooks.Row(2, person.Name, person.Email, person.Position, person.Start).Replace("</row>", "<c r=\"E2\"><v>211234567</v></c></row>", StringComparison.Ordinal));

        var row = Assert.Single((await PreviewOkAsync(admin, file)).Rows);

        Assert.Equal(ImportOutcome.Import, row.Outcome);
        var warning = Assert.Single(row.Problems);
        Assert.True(warning.IsWarning);
        Assert.Equal(ImportColumn.Phone, warning.Column);
    }

    [Fact]
    [Trait("AC", "AC-54.18")]
    public async Task The_preview_shows_the_rows_and_only_counts_the_personal_columns()
    {
        using var admin = await AdminAsync();
        var site = Unique("Wharf");
        var first = new ImportPerson
        {
            Phone = "021 999 1111",
            Born = "1990-11-02",
            Address = "7 Hidden Road",
            ContactName = "Hidden Contact",
            ContactPhone = "027 999 2222",
            Relationship = "Hidden Cousin",
            Site = site,
            SiteStart = "2025-02-01",
        };
        var file = Book(first, new ImportPerson { Phone = "022 333" });

        using var response = await PostPreviewAsync(admin, file);
        var body = await response.Content.ReadAsStringAsync();
        var preview = await PreviewOkAsync(admin, file);

        Assert.Equal((2, 0, 0), (preview.ToImport, preview.Skipped, preview.WithErrors));
        var row = preview.Rows[0];
        Assert.Equal(
            (2, first.Name, first.Email, "Cleaner", new DateOnly(2024, 5, 13), site, new DateOnly(2025, 2, 1)),
            (row.RowNumber, row.FullName, row.Email, row.PositionTitle, row.StartDate!.Value, row.SiteName, row.SiteStartDate!.Value));
        Assert.Equal(
            [
                new(ImportColumn.Phone, 2), new(ImportColumn.DateOfBirth, 1), new(ImportColumn.Address, 1),
                new(ImportColumn.EmergencyContactName, 1), new(ImportColumn.EmergencyContactPhone, 1),
                new(ImportColumn.EmergencyContactRelationship, 1),
            ],
            preview.PersonalColumns);
        Assert.All(Hidden, hidden => Assert.DoesNotContain(hidden, body));
    }

    [Fact]
    [Trait("AC", "AC-54.19")]
    public async Task A_preview_saves_nothing()
    {
        using var admin = await AdminAsync();
        var file = Book(new ImportPerson { Site = Unique("Nowhere") });
        var before = await CountsAsync();

        await PreviewOkAsync(admin, file);

        Assert.Equal(before, await CountsAsync());
    }

    private async Task<(int, int, int, int, int, int)> CountsAsync() => await factory.QueryAsync(async db => (
        await db.Employees.CountAsync(), await db.Sites.CountAsync(), await db.EmployeeSites.CountAsync(),
        await db.AuditLogs.CountAsync(), await db.EmailOutbox.CountAsync(), factory.StoredFiles().Count));
}
