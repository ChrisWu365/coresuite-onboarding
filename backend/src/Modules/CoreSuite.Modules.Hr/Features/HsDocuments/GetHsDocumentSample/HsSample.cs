using CoreSuite.Modules.Hr.Features.Documents;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocumentSample;

/// <summary>An induction outline: the usual headings with placeholders for the site's own hazards and controls. No site content is drafted here.</summary>
internal static class HsSample
{
    public static byte[] Build() => SampleDocxBuilder.Build("Site health and safety induction", SampleDocument.HsMarker,
    [
        new("Site overview",
            "[Describe the site, what is done there and who to ask for help.]"),
        new("Hazards and controls",
            "[List each hazard on this site and the control that applies to it, for example moving vehicles, noise, manual handling.]"),
        new("Emergency procedures",
            "[State the alarm signal, the evacuation route, the assembly point and the first aid arrangements.]"),
        new("Personal protective equipment",
            "[State what must be worn and where it is kept.]"),
        new("Incident reporting",
            "[State how to report an incident, a near miss or an injury, and to whom.]"),
        new("Worker responsibilities",
            "[State what the worker must do to keep themselves and others safe, and their right to stop unsafe work.]"),
    ]);
}
