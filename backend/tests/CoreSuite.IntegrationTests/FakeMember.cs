using CoreSuite.SharedKernel;

namespace CoreSuite.IntegrationTests;

/// <summary>An <see cref="ICurrentMember"/> with exactly the permissions a test names, for tests that call a handler directly.</summary>
internal sealed class FakeMember(IEnumerable<PermissionKey> permissions) : ICurrentMember
{
    public IReadOnlySet<PermissionKey> Permissions { get; } = new HashSet<PermissionKey>(permissions);

    /// <summary>Every permission there is (an Owner).</summary>
    public static FakeMember All => new(Enum.GetValues<PermissionKey>());

    /// <summary>Every permission except the given ones.</summary>
    public static FakeMember AllExcept(params PermissionKey[] missing) => new(Enum.GetValues<PermissionKey>().Except(missing));

    public bool SiteLimited => false;

    public bool Has(PermissionKey permission) => Permissions.Contains(permission);
}
