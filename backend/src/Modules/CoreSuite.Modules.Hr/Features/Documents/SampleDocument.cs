using CoreSuite.Modules.Hr.ContractTemplates;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// The starter files an admin can download (contract template, H&amp;S document) carry a marker sentence so that an
/// unedited sample cannot be uploaded as a real template (AC-20.7, AC-20.8). The guard looks for the shared
/// <see cref="Stem"/>, so each sample may word the rest of its sentence for its own subject.
/// </summary>
internal static class SampleDocument
{
    /// <summary>What every marker starts with; the guard matches exactly this, case-sensitive.</summary>
    public const string Stem = "SAMPLE ONLY:";

    public const string ContractMarker = Stem + " not legal advice. Replace this wording and review it before use.";

    public const string HsMarker = Stem + " not health and safety advice. Replace this wording and review it before use.";

    /// <summary>The 400 on <c>file</c> when an upload still holds the marker.</summary>
    public const string Refusal = "This document still contains the sample wording. Replace the sample text, then upload it again.";

    /// <summary>
    /// True when any text of the package (body, tables, headers, footers, runs joined like the tag scanner does) holds the
    /// marker stem. An XML-unreadable package is not "marked": the checks that follow (tags, conversion) refuse it with their own error.
    /// </summary>
    public static bool IsMarked(Stream docx)
    {
        try
        {
            return DocxTemplate.ReadText(docx).Any(text => text.Contains(Stem, StringComparison.Ordinal));
        }
        catch (DocxUnreadableException)
        {
            return false;
        }
    }
}
