using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>
/// The candidate's signature on the agreement. Exactly one of <see cref="DrawnSignaturePng"/> and
/// <see cref="TypedSignature"/> is given.
/// </summary>
/// <param name="Consent">The ticked consent to sign electronically; <c>false</c> is refused.</param>
/// <param name="DrawnSignaturePng">The drawn signature as a base64 PNG (at most 1 MB request); <c>null</c> when typed.</param>
/// <param name="TypedSignature">The typed signature; it must equal the candidate's legal name (ignoring case and extra spaces); <c>null</c> when drawn.</param>
public sealed record SignAgreementRequest(
    [property: JsonRequired] bool Consent, string? DrawnSignaturePng, string? TypedSignature);

/// <summary>The signing succeeded; the candidate is now <c>ContractSigned</c>.</summary>
/// <param name="SignedAt">When the agreement was signed (UTC).</param>
/// <param name="EmailSent"><c>false</c> when the confirmation email could not be sent; the signing stands and the candidate downloads the copy instead.</param>
public sealed record SignAgreementResponse(DateTimeOffset SignedAt, bool EmailSent);

/// <summary>How the signing request's client is recorded.</summary>
internal static class SigningClient
{
    /// <summary>Stored and printed when the request carries no address.</summary>
    public const string UnknownAddress = "unknown";

    /// <summary>The address as text; an IPv4 address that arrived IPv4-mapped (<c>::ffff:1.2.3.4</c>) is shown as plain IPv4.</summary>
    public static string Describe(System.Net.IPAddress? address) =>
        address is null ? UnknownAddress : (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
}
