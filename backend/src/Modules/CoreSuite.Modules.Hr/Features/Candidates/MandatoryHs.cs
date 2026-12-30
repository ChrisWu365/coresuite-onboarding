using CoreSuite.Modules.Hr.HsDocuments;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>Which mandatory H&amp;S documents a new employee is still missing: what the activation assigns and the bulk check counts.</summary>
public static class MandatoryHs
{
    public static IEnumerable<HsDocument> Missing(IEnumerable<HsDocument> documents, IReadOnlySet<(Guid DocumentId, int Version)> completed) =>
        documents.Where(document => document.AppliesToNewWorkers && !completed.Contains((document.Id, document.CurrentVersion)));
}
