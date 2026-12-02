using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Sites;

/// <summary>A physical work location. Names are unique regardless of case (enforced by the database).</summary>
public sealed class Site : AuditableEntity
{
    public const int NameMaxLength = 200;

    public const int AddressMaxLength = 500;

    public Site(string name, string? address)
    {
        Id = Guid.CreateVersion7();
        Update(name, address);
    }

    // Used by EF Core when it materializes a row.
    private Site()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Free text; empty when the site has no address on record.</summary>
    public string Address { get; private set; } = string.Empty;

    /// <summary>Inactive sites are kept for history but hidden from default lists.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>Renames the site and replaces its address. Surrounding whitespace is not significant.</summary>
    public void Update(string name, string? address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmedName = name.Trim();
        var trimmedAddress = address?.Trim() ?? string.Empty;
        if (trimmedName.Length > NameMaxLength)
        {
            throw new ArgumentException($"A site name has at most {NameMaxLength} characters.", nameof(name));
        }

        if (trimmedAddress.Length > AddressMaxLength)
        {
            throw new ArgumentException($"A site address has at most {AddressMaxLength} characters.", nameof(address));
        }

        Name = trimmedName;
        Address = trimmedAddress;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
