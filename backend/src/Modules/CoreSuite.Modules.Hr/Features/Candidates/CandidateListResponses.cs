using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>The order of the candidate list.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandidateSort>))]
public enum CandidateSort
{
    /// <summary>Newest first (the default).</summary>
    Newest,

    /// <summary>Oldest first.</summary>
    Oldest,

    /// <summary>By name, ignoring case.</summary>
    Name,
}

/// <summary>A tab of the candidate list.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandidateTab>))]
public enum CandidateTab
{
    /// <summary>Everyone still on the way in: <c>NeedsYou</c> and <c>WaitingOnCandidate</c>.</summary>
    InProgress,

    /// <summary>HR has something to do.</summary>
    NeedsYou,

    /// <summary>The next step is the candidate's.</summary>
    WaitingOnCandidate,

    /// <summary><c>Active</c> or <c>Closed</c>.</summary>
    Finished,
}

/// <summary>One page of the candidate list.</summary>
/// <param name="Items">The candidates of this page; empty for a page past the end.</param>
/// <param name="TotalCount">Candidates that match every filter and the search, on all pages.</param>
/// <param name="Page">The page asked for, from 1.</param>
/// <param name="PageSize">The most candidates a page holds.</param>
/// <param name="Counts">How many each tab would list.</param>
public sealed record CandidatePage(IReadOnlyList<CandidateSummary> Items, int TotalCount, int Page, int PageSize, CandidateCounts Counts);

/// <summary>
/// The number of candidates per tab under the same search and <c>linkExpired</c>; <c>status</c>, <c>tab</c> and <c>page</c>
/// do not change them.
/// </summary>
/// <param name="InProgress"><c>NeedsYou</c> plus <c>WaitingOnCandidate</c>.</param>
/// <param name="NeedsYou">HR has something to do.</param>
/// <param name="WaitingOnCandidate">The next step is the candidate's.</param>
/// <param name="Finished"><c>Active</c> or <c>Closed</c>.</param>
/// <param name="ReadyToActivate"><c>ReadyForActivation</c>: the people a bulk activation can take.</param>
public sealed record CandidateCounts(int InProgress, int NeedsYou, int WaitingOnCandidate, int Finished, int ReadyToActivate);
