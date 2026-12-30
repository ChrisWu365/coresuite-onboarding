using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;

/// <summary>The query of the candidate list: the filters, the search, the order and the page.</summary>
public sealed class CandidateListQuery : CandidateListFilter
{
    /// <summary>The page, from 1 (the default) to 1,000,000.</summary>
    [FromQuery(Name = "page")]
    public int Page { get; set; } = 1;
}

/// <summary>Which candidates, in which order. Every member is optional and they are combined with AND.</summary>
public class CandidateListFilter
{
    // Status names only: the default enum binding would also take numbers, defined or not.
    /// <summary>Only candidates in this status.</summary>
    [FromQuery(Name = "status"), ModelBinder<EnumNameModelBinder<CandidateStatus>>]
    public CandidateStatus? Status { get; set; }

    /// <summary>Only the candidates of this tab.</summary>
    [FromQuery(Name = "tab"), ModelBinder<EnumNameModelBinder<CandidateTab>>]
    public CandidateTab? Tab { get; set; }

    /// <summary>Only candidates whose link has expired while they still need it.</summary>
    [FromQuery(Name = "linkExpired")]
    public bool LinkExpired { get; set; }

    /// <summary>A part of the name or position, or a whole email address. At most 254 characters after trimming.</summary>
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    /// <summary>The order; <c>Newest</c> when absent.</summary>
    [FromQuery(Name = "sort"), ModelBinder<EnumNameModelBinder<CandidateSort>>]
    public CandidateSort? Sort { get; set; }
}
