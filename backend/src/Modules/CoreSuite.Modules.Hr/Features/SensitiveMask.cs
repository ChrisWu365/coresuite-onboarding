using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CoreSuite.Modules.Hr.Features;

/// <summary>
/// The partly hidden text an admin page shows before "Show" (AC-28.2, slice 41). Made on the server so that a response holds no
/// full value of the groups <c>Personal</c>, <c>Health</c> and <c>Pay</c>. Same rules as the former frontend <c>mask.ts</c>.
/// </summary>
internal static partial class SensitiveMask
{
    private const char Dot = '•';

    /// <summary>Digits before the last <paramref name="keep"/> become a dot, separators stay. A value with that many digits or fewer is fully masked.</summary>
    public static string Digits(string value, int keep)
    {
        var total = value.Count(char.IsAsciiDigit);
        var visibleFrom = total <= keep ? int.MaxValue : total - keep;
        var seen = 0;
        var masked = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            masked.Append(char.IsAsciiDigit(character) ? (seen++ < visibleFrom ? Dot : character) : character);
        }

        return masked.ToString();
    }

    /// <summary><c>2026-03-01</c> becomes <c>•• ••• 2026</c>.</summary>
    public static string Date(DateOnly date) => $"{Dot}{Dot} {Dot}{Dot}{Dot} {date.Year.ToString("0000", CultureInfo.InvariantCulture)}";

    /// <summary>Keeps only the part after the last comma: <c>1 Queen Street, Auckland</c> becomes <c>•••, Auckland</c>; no comma gives <c>•••</c>.</summary>
    public static string Address(string address)
    {
        var comma = address.LastIndexOf(',');
        var rest = comma < 0 ? string.Empty : address[(comma + 1)..].Trim();
        return rest.Length > 0 ? $"{new string(Dot, 3)}, {rest}" : new string(Dot, 3);
    }

    /// <summary>IPv4 keeps its first two parts, IPv6 its first group; anything else is fully masked.</summary>
    public static string Ip(string ip)
    {
        var v4 = IPv4().Match(ip);
        if (v4.Success)
        {
            return $"{v4.Groups[1].Value}.{v4.Groups[2].Value}.{new string(Dot, 3)}.{new string(Dot, 3)}";
        }

        var group = ip.Contains(':', StringComparison.Ordinal) ? ip.Split(':')[0] : string.Empty;
        return group.Length > 0 ? $"{group}:{new string(Dot, 3)}" : new string(Dot, 3);
    }

    /// <summary>Keeps the first word: <c>Mozilla/5.0 (Windows NT 10.0)</c> becomes <c>Mozilla/5.0 •••</c>.</summary>
    public static string UserAgent(string userAgent)
    {
        var first = userAgent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return first is null ? new string(Dot, 3) : $"{first} {new string(Dot, 3)}";
    }

    [GeneratedRegex(@"^(\d{1,3})\.(\d{1,3})\.\d{1,3}\.\d{1,3}$")]
    private static partial Regex IPv4();
}
