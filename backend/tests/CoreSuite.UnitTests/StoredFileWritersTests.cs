namespace CoreSuite.UnitTests;

public class StoredFileWritersTests
{
    /// <summary>The deletion of a company finds its files through <c>hr.documents</c> only: a new place that stores files must be added there first (AC-60.16).</summary>
    [Fact]
    [Trait("AC", "AC-60.16")]
    public void Only_the_known_places_store_files()
    {
        var source = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(source.FullName, "CoreSuite.slnx")))
        {
            source = source.Parent!;
        }

        var callers = Directory.EnumerateFiles(Path.Combine(source.FullName, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains(".UploadAsync(", StringComparison.Ordinal))
            .Select(Path.GetFileName);

        Assert.Equal(["DocumentFileCommit.cs"], callers);
    }
}
