using System.Collections.Concurrent;
using System.Reflection;
using PdfSharp.Fonts;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>
/// Serves the Liberation Sans faces embedded in this assembly (SIL OFL, licence beside the files), so sealing needs no
/// font installed on the host (the API runs in a Linux container). Bold italic is the bold face with a simulated slant.
/// </summary>
internal sealed class LiberationFontResolver : IFontResolver
{
    public const string FamilyName = "Liberation Sans";

    private static readonly object Gate = new();
    private static readonly ConcurrentDictionary<string, byte[]> Faces = new(StringComparer.Ordinal);

    /// <summary>Registers the resolver once for the process: <c>GlobalFontSettings</c> is global, so this is idempotent and thread-safe.</summary>
    public static void EnsureRegistered()
    {
        lock (Gate)
        {
            if (GlobalFontSettings.FontResolver is not LiberationFontResolver)
            {
                GlobalFontSettings.FontResolver = new LiberationFontResolver();
            }
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        // Every family the code asks for maps to Liberation Sans: no other font is available.
        if (isBold)
        {
            return new FontResolverInfo("LiberationSans-Bold.ttf", mustSimulateBold: false, mustSimulateItalic: isItalic);
        }

        return new FontResolverInfo(isItalic ? "LiberationSans-Italic.ttf" : "LiberationSans-Regular.ttf");
    }

    public byte[]? GetFont(string faceName) => Faces.GetOrAdd(faceName, Load);

    private static byte[] Load(string faceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Fonts." + faceName)
            ?? throw new InvalidOperationException($"The embedded font {faceName} is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
