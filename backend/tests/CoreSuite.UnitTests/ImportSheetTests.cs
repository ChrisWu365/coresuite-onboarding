using CoreSuite.Modules.Hr.Features.Employees.Import;
using static CoreSuite.UnitTests.ImportWorkbooks;

namespace CoreSuite.UnitTests;

public class ImportSheetTests
{
    private static ImportSheet Read(string rows)
    {
        var result = ImportSheet.Read(Book(rows));
        Assert.True(result.IsSuccess, result.IsSuccess ? "" : result.Error.Message);
        return result.Value;
    }

    private static (string Code, string Message) Refusal(string rows)
    {
        var result = ImportSheet.Read(Book(rows));
        Assert.False(result.IsSuccess);
        Assert.Equal("file", result.Error.Field);
        return (result.Error.Code, result.Error.Message);
    }

    private static readonly string Required = Row(1, "Full name", "Email", "Position", "Start date");

    [Fact]
    [Trait("AC", "AC-54.4")]
    public void Headings_in_any_order_and_case_become_the_values_of_the_rows()
    {
        var sheet = Read(
            Row(1, " site start DATE ", "EMAIL", "Shoe size", "full   name", "position", "start date", "Site", "phone", "Date of birth",
                "Address", "Emergency contact name", "Emergency contact phone", "Emergency contact relationship", null)
            + Row(4, "2026-02-01", "ana@example.com", "42", "Ana Ng", "Labourer", "9/1/2026", "Yard", "021 123", "1-2-1990",
                "1 Road", "Bo", "022", "Parent", "unheaded"));

        var row = Assert.Single(sheet.Rows);
        Assert.Equal(["Shoe size"], sheet.IgnoredColumns);
        Assert.Equal(
            new ImportCandidateRow(4, "Ana Ng", "ana@example.com", "Labourer", new DateOnly(2026, 1, 9), "021 123", new DateOnly(1990, 2, 1),
                "1 Road", "Bo", "022", "Parent", "Yard", new DateOnly(2026, 2, 1), []),
            row with { Problems = [] });
        Assert.Empty(row.Problems);
    }

    [Fact]
    [Trait("AC", "AC-54.8")]
    public void Every_unreadable_value_is_a_problem_of_its_column_and_personal_values_are_not_repeated()
    {
        var headings = Row(1, "Full name", "Email", "Position", "Start date", "Date of birth", "Address", "Site start date");
        var cells = "<row r=\"2\"><c r=\"A2\" t=\"e\"><v>#REF!</v></c>" + Text("D2", "soon") + Text("E2", "31/2/1990")
            + "<c r=\"F2\" t=\"e\"><v>#N/A</v></c><c r=\"G2\"><v>1e200</v></c></row>";

        var row = Assert.Single(Read(headings + cells).Rows);

        Assert.Equal(
            [ImportColumn.FullName, ImportColumn.StartDate, ImportColumn.DateOfBirth, ImportColumn.Address, ImportColumn.SiteStartDate],
            row.Problems.Select(problem => problem.Column!.Value));
        Assert.All(row.Problems, problem => Assert.False(problem.IsWarning));
        Assert.All(row.Problems, problem => Assert.DoesNotContain("1990", problem.Message, StringComparison.Ordinal));
        Assert.All(row.Problems, problem => Assert.DoesNotContain("#N/A", problem.Message, StringComparison.Ordinal));
        Assert.Equal((null, null, null, null, null), (row.FullName, row.StartDate, row.DateOfBirth, row.Address, row.SiteStartDate));
    }

    [Fact]
    [Trait("AC", "AC-54.9")]
    public void A_phone_number_stored_as_a_number_is_a_warning_and_dates_may_be_serials()
    {
        var headings = Row(1, "Full name", "Email", "Position", "Start date", "Phone", "Emergency contact phone");
        var cells = "<row r=\"2\"><c r=\"D2\"><v>46090</v></c><c r=\"E2\"><v>2.11234567E8</v></c><c r=\"F2\"><v>21</v></c></row>";

        var row = Assert.Single(Read(headings + cells).Rows);

        Assert.Equal((new DateOnly(2026, 3, 9), "211234567", "21"), (row.StartDate, row.Phone, row.EmergencyContactPhone));
        Assert.Equal(
            [(ImportColumn.Phone, true), (ImportColumn.EmergencyContactPhone, true)],
            row.Problems.Select(problem => (problem.Column!.Value, problem.IsWarning)));
        Assert.All(row.Problems, problem => Assert.DoesNotContain("21", problem.Message, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void Missing_required_headings_are_all_named()
    {
        var (code, message) = Refusal(Row(1, "Email", "Shoe size") + Row(2, "ana@example.com"));

        Assert.Equal("import_missing_columns", code);
        Assert.Contains("Full name, Position, Start date", message, StringComparison.Ordinal);
        Assert.Equal("import_missing_columns", Refusal(Row(2, "Full name", "Email", "Position", "Start date")).Code);
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void A_repeated_heading_and_a_sheet_without_rows_are_refused()
    {
        var (code, message) = Refusal(Row(1, "Full name", "Email", "Position", "Start date", "EMAIL") + Row(2, "Ana"));

        Assert.Equal("import_duplicate_column", code);
        Assert.Contains("Email", message, StringComparison.Ordinal);
        Assert.Equal("import_no_rows", Refusal(Required).Code);
        Assert.Equal("import_no_rows", Refusal("").Code);
        // A column nobody knows may repeat.
        Assert.Single(Read(Row(1, "Full name", "Email", "Position", "Start date", "Note", "Note") + Row(2, "Ana")).Rows);
    }
}
