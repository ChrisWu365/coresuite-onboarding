using System.Text.RegularExpressions;

namespace CoreSuite.UnitTests;

/// <summary>An uploaded Office file is parsed only through <c>OfficeParsing</c>, so a new caller cannot forget the limit of two.</summary>
public partial class OfficeParsingArchitectureTests
{
    [Fact]
    public void Only_OfficeParsing_calls_the_parsers_of_uploaded_Office_files()
    {
        var offenders = TenantSourceRules.SourceFiles()
            .Where(file => Path.GetFileName(file) != "OfficeParsing.cs")
            .SelectMany(file => File.ReadLines(file)
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && ParserCall().IsMatch(line))
                .Select(line => $"{Path.GetFileName(file)}: {line.Trim()}"))
            .ToList();

        // Inside the parsers themselves: the package check reads the parts, the sample check reads the text, the sheet reads the workbook,
        // and one place per format opens the package.
        string[] internalCalls = ["DocxUploadRules.cs: DocxTemplate.CheckParts(", "SampleDocument.cs: return DocxTemplate.ReadText(", "ImportSheet.cs: var read = WorkbookReader.Read(",
            "DocxTemplate.cs: Step(() => WordprocessingDocument.Open(", "WorkbookReader.cs: using var document = SpreadsheetDocument.Open("];

        Assert.DoesNotContain(offenders, offender => !internalCalls.Any(call => offender.StartsWith(call, StringComparison.Ordinal)));
    }

    [GeneratedRegex(@"\b(DocxTemplate\.(Merge|ReadTokens|ReadText|CheckParts)|DocxUploadRules\.PackageProblem|(Wordprocessing|Spreadsheet)Document\.Open|SampleDocument\.IsMarked|ImportSheet\.Read|WorkbookReader\.Read)\(?")]
    private static partial Regex ParserCall();
}
