using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Contracts;

/// <summary>How the candidate produced the signature.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SignatureMethod>))]
public enum SignatureMethod
{
    /// <summary>Drawn with a pointer on the signature pad.</summary>
    Drawn,

    /// <summary>Typed as the candidate's name.</summary>
    Typed,
}

/// <summary>
/// The evidence of one electronic signature (Slice 14): who signed which contract, when, from where, and the hashes
/// of the unsigned and the sealed PDF. Immutable: it is inserted once and never updated or deleted.
/// </summary>
public sealed class ContractSignature : AuditableEntity
{
    public const int IpAddressMaxLength = 45;
    public const int UserAgentMaxLength = 512;
    public const int TypedNameMaxLength = 200;

    // Used by EF Core when it materializes a row.
    private ContractSignature()
    {
    }

    public Guid Id { get; private set; }

    public Guid ContractId { get; private set; }

    public Guid CandidateId { get; private set; }

    /// <summary>The sealed PDF (document type <c>SignedContracts</c>).</summary>
    public Guid SignedDocumentId { get; private set; }

    /// <summary>UTC; the New Zealand time is derived from it when shown.</summary>
    public DateTimeOffset SignedAt { get; private set; }

    public string IpAddress { get; private set; } = string.Empty;

    /// <summary>Truncated to <see cref="UserAgentMaxLength"/>.</summary>
    public string UserAgent { get; private set; } = string.Empty;

    /// <summary>Always true: a signature without the consent is never stored.</summary>
    public bool ConsentGiven { get; private set; }

    public SignatureMethod Method { get; private set; }

    public string? TypedName { get; private set; }

    /// <summary>Lowercase hex SHA-256 of the unsigned PDF.</summary>
    public string UnsignedSha256 { get; private set; } = string.Empty;

    /// <summary>Lowercase hex SHA-256 of the sealed PDF.</summary>
    public string SignedSha256 { get; private set; } = string.Empty;

    public static ContractSignature Create(
        Guid contractId,
        Guid candidateId,
        Guid signedDocumentId,
        DateTimeOffset signedAt,
        string ipAddress,
        string userAgent,
        SignatureMethod method,
        string? typedName,
        string unsignedSha256,
        string signedSha256) => new()
        {
            Id = Guid.CreateVersion7(),
            ContractId = contractId,
            CandidateId = candidateId,
            SignedDocumentId = signedDocumentId,
            SignedAt = signedAt.ToUniversalTime(),
            IpAddress = ipAddress.Length > IpAddressMaxLength ? ipAddress[..IpAddressMaxLength] : ipAddress,
            UserAgent = userAgent.Length > UserAgentMaxLength ? userAgent[..UserAgentMaxLength] : userAgent,
            ConsentGiven = true,
            Method = method,
            TypedName = typedName,
            UnsignedSha256 = unsignedSha256,
            SignedSha256 = signedSha256,
        };
}
