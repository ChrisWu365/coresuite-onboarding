namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// The most common passwords of 8 or more characters (SecLists, MIT; <c>common-passwords.NOTICE.txt</c> names the source and the
/// licence), compared without regard to case. Loaded on first use from the assembly.
/// </summary>
public static class CommonPasswords
{
    private const string ResourceName = "CoreSuite.Modules.Identity.Security.common-passwords.txt";

    private static readonly Lazy<HashSet<string>> List = new(Load);

    public static bool Contains(string password) => List.Value.Contains(password);

    public static int Count => List.Value.Count;

    private static HashSet<string> Load()
    {
        using var stream = typeof(CommonPasswords).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        using var reader = new StreamReader(stream);
        var entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            entries.Add(line);
        }

        return entries;
    }
}
