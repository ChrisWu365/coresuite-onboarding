using PdfSharp.Drawing;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>Greedy word wrap for the sealer; a word wider than the line (a hash, a long token) is cut by characters.</summary>
internal static class TextLayout
{
    /// <summary>Text positioned by its baseline, left aligned.</summary>
    public static readonly XStringFormat Baseline = new() { Alignment = XStringAlignment.Near, LineAlignment = XLineAlignment.BaseLine };

    public static List<string> Wrap(XGraphics graphics, XFont font, string text, double width)
    {
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : $"{current} {word}";
            if (graphics.MeasureString(candidate, font).Width <= width)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
            }

            current = word;
            while (graphics.MeasureString(current, font).Width > width && current.Length > 1)
            {
                var cut = current.Length - 1;
                while (cut > 1 && graphics.MeasureString(current[..cut], font).Width > width)
                {
                    cut--;
                }

                lines.Add(current[..cut]);
                current = current[cut..];
            }
        }

        lines.Add(current);
        return lines;
    }
}
