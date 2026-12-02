namespace CoreSuite.SharedKernel;

/// <summary>Base type for business entities that carry an audit trail. All timestamps are UTC.</summary>
public abstract class AuditableEntity
{
    public DateTimeOffset CreatedAt { get; set; }

    public string? CreatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }
}
