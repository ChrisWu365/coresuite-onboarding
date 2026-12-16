namespace CoreSuite.SharedKernel;

/// <summary>
/// The tenant every pre-multi-tenancy row belongs to. The Identity migration creates it and the Hr migration of
/// slice 39 stamps its rows with the same id, so the value must never change.
/// </summary>
public static class DefaultTenant
{
    public const string Id = "0197f3a0-0000-7000-8000-000000000001";

    public const string Name = "A Company";
}
