using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Contracts;

/// <summary>
/// Lifecycle of an employment contract. Serialized by name in JSON and stored by name in the database.
/// <c>Draft</c> exists for completeness: a contract is created directly in <c>ReadyToSend</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ContractStatus>))]
public enum ContractStatus
{
    Draft,
    ReadyToSend,
    Sent,
    [SuppressMessage("Naming", "CA1720:Identifier contains type name", Justification = "Domain term: a signed contract, not a signed integer type.")]
    Signed,
    Cancelled,
    Expired,
}

public enum ContractTrigger
{
    Ready,
    Send,
    Sign,
    Cancel,
    Expire,
}
