using CoreSuite.Modules.Hr.Contracts;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>
/// The evidence of the candidate's signed H&amp;S declaration, present once the candidate has signed. The per-version outcome
/// (quiz passed or read confirmed, when, attempts) is on each locked H&amp;S item of the candidate detail. Download the
/// acknowledgement PDF through <c>GET api/admin/candidates/{id}/hs-acknowledgement</c>.
/// </summary>
/// <param name="SignedAt">When the declaration was signed (UTC).</param>
/// <param name="SignedAtNz">The same moment in New Zealand time with its zone, e.g. <c>8 December 2026 14:05 NZDT</c>.</param>
/// <param name="IpAddressMasked">The address the signing request came from, partly hidden (IPv4: first two parts); <c>null</c> when the caller lacks <c>sensitive_data.read</c> (<c>Personal</c> is then in <c>withheld</c>). The full address comes from <c>POST api/admin/candidates/{id}/personal-details</c>.</param>
/// <param name="UserAgentMasked">The browser's user agent, partly hidden (first word only).</param>
/// <param name="Method"><c>Drawn</c> or <c>Typed</c>.</param>
/// <param name="TypedName">The typed signature; <c>null</c> when drawn.</param>
/// <param name="PdfSha256">SHA-256 (lowercase hex) of the acknowledgement PDF.</param>
/// <param name="DocumentId">The acknowledgement PDF document.</param>
public sealed record CandidateInduction(
    DateTimeOffset SignedAt,
    string SignedAtNz,
    string? IpAddressMasked,
    string UserAgentMasked,
    SignatureMethod Method,
    string? TypedName,
    string PdfSha256,
    Guid DocumentId);
