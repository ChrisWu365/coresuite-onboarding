using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// What the export holds of every table of HR, by database column names; <c>tenant_id</c> is left out everywhere. A test
/// compares it with the database, so a new table or column needs a decision here (AC-51.9).
/// </summary>
public static partial class ExportCatalogue
{
    private const string EncryptedForm = "the stored, encrypted form of ";
    private const string LinkHash = "a hash of a private link";
    private const string Fingerprint = "a fingerprint of the email address, only used to find duplicates";

    /// <summary>The folder or label of each kind of file.</summary>
    public static readonly IReadOnlyDictionary<short, string> DocumentKinds = new Dictionary<short, string>
    {
        [DocumentTypeIds.CandidateDocs] = "Candidate documents",
        [DocumentTypeIds.IdDocs] = "ID documents",
        [DocumentTypeIds.EmploymentContracts] = "Employment contracts",
        [DocumentTypeIds.SignedContracts] = "Signed contracts",
        [DocumentTypeIds.HsDocs] = "Health and safety documents",
        [DocumentTypeIds.Qualifications] = "Qualifications",
        [DocumentTypeIds.Other] = "Other",
        [DocumentTypeIds.RightToWork] = "Right to work",
        [DocumentTypeIds.ContractTemplates] = "Contract templates",
        [DocumentTypeIds.HsAcknowledgements] = "H&S acknowledgement",
    };

    public static readonly IReadOnlyList<ExportTableSpec> Tables = [.. People(), .. Company()];

    /// <summary>Tables of HR that the export leaves out whole.</summary>
    public static readonly IReadOnlyDictionary<string, string> LeftOutTables = new Dictionary<string, string>
    {
        ["deleted_files"] = "files of a deleted company that are still to be removed",
    };

    private static ExportTableSpec Table(string name, string description, string columns) => new(name, name, description, columns.Split(' '));
}
