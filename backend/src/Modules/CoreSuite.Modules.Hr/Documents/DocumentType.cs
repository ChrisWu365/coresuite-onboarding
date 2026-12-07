namespace CoreSuite.Modules.Hr.Documents;

/// <summary>Lookup row classifying a <see cref="Document"/>. The set is fixed and seeded by migration.</summary>
public sealed class DocumentType
{
    public short Id { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }
}

/// <summary>The seeded ids of <see cref="DocumentType"/>, for rules that depend on the kind of document.</summary>
public static class DocumentTypeIds
{
    public const short CandidateDocs = 1;
    public const short IdDocs = 2;
    public const short EmploymentContracts = 3;
    public const short SignedContracts = 4;
    public const short HsDocs = 5;
    public const short Qualifications = 6;
    public const short Other = 7;
    public const short RightToWork = 8;
    public const short ContractTemplates = 9;

    /// <summary>
    /// Every type an administrator may upload through the candidate and employee document endpoints. Contract templates
    /// are not in it: they are uploaded only by their own feature.
    /// </summary>
    public static readonly IReadOnlySet<short> All =
        new HashSet<short> { CandidateDocs, IdDocs, EmploymentContracts, SignedContracts, HsDocs, Qualifications, Other, RightToWork };

    /// <summary>What a candidate may upload through the public link; the other types are for administrators.</summary>
    public static readonly IReadOnlySet<short> AllowedForCandidates = new HashSet<short> { CandidateDocs, IdDocs, Qualifications, Other, RightToWork };

    /// <summary>
    /// What an administrator may upload for an employee. Contract types belong to the contract workflow and
    /// health and safety documents to their own feature; candidate documents stay with the candidate.
    /// </summary>
    public static readonly IReadOnlySet<short> AllowedForEmployees = new HashSet<short> { IdDocs, Qualifications, Other };
}
