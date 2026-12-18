namespace CoreSuite.IntegrationTests;

/// <summary>
/// The partly hidden text of AC-28.2 as the tests expect it, written out by hand and independent of the server's helper
/// (<c>SensitiveMask</c>): a test that called that would agree with its own mistakes.
/// </summary>
internal static class Masked
{
    private const string Dots = "•••";

    public static string Date(DateOnly date) => $"•• ••• {date.Year}";

    /// <summary>Keeps the last <paramref name="keep"/> digits and every separator.</summary>
    public static string Digits(string value, int keep)
    {
        var total = value.Count(char.IsAsciiDigit);
        var seen = 0;
        return string.Concat(value.Select(character => char.IsAsciiDigit(character) && seen++ < total - keep ? '•' : character));
    }

    /// <summary>Keeps the part after the last comma.</summary>
    public static string Address(string address)
    {
        var comma = address.LastIndexOf(',');
        return comma < 0 ? Dots : $"{Dots}, {address[(comma + 1)..].Trim()}";
    }

    /// <summary>An IPv4 address keeps its first two parts.</summary>
    public static string Ip(string ipv4)
    {
        var parts = ipv4.Split('.');
        return $"{parts[0]}.{parts[1]}.{Dots}.{Dots}";
    }

    /// <summary>Keeps the first word.</summary>
    public static string UserAgent(string userAgent) => $"{userAgent.Split(' ')[0]} {Dots}";
}
