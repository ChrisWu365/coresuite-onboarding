using CoreSuite.Modules.Hr.Features.Employees.Import;

namespace CoreSuite.UnitTests;

/// <summary>The fingerprint of a preview (AC-54.22).</summary>
public class ImportHashTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);

    private static EmployeeImportRow Row(params string[] messages) => new(
        2, "A", "a@example.com", "B", Today, null, null, ImportOutcome.Error, null,
        [.. messages.Select(message => new ImportProblem(null, message, false))]);

    [Fact]
    [Trait("AC", "AC-54.22")]
    public void It_changes_with_the_day_the_file_and_the_result_and_cannot_be_shifted_between_values()
    {
        var hash = ImportHash.Of([1, 2], Today, [Row("ab", "c")], [null]);

        Assert.Equal(hash, ImportHash.Of([1, 2], Today, [Row("ab", "c")], [null]));
        Assert.Equal(64, hash.Length);
        Assert.NotEqual(hash, ImportHash.Of([1, 2], Today.AddDays(1), [Row("ab", "c")], [null]));
        Assert.NotEqual(hash, ImportHash.Of([1, 3], Today, [Row("ab", "c")], [null]));
        Assert.NotEqual(hash, ImportHash.Of([1, 2], Today, [Row("a", "bc")], [null]));
        Assert.NotEqual(hash, ImportHash.Of([1, 2], Today, [Row("ab", "c")], ["yard"]));
    }
}
