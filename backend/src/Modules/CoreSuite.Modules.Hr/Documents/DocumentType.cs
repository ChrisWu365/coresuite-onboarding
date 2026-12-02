namespace CoreSuite.Modules.Hr.Documents;

/// <summary>Lookup row classifying a <see cref="Document"/>. The set is fixed and seeded by migration.</summary>
public sealed class DocumentType
{
    public short Id { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }
}
