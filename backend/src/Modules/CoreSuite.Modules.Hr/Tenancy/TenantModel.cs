using Finbuckle.MultiTenant.EntityFrameworkCore.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Tenancy;

/// <summary>
/// How a business table belongs to a tenant (Slice 39): a <c>tenant_id varchar(64) NOT NULL</c> column mapped as the shadow
/// property Finbuckle calls <c>TenantId</c>, so entities carry no tenant property. Finbuckle sets it on insert, filters every
/// query by it, and refuses a change of it.
/// </summary>
internal static class TenantModel
{
    public const string Property = "TenantId";

    public const string Column = "tenant_id";

    public const int MaxLength = 64;

    /// <summary>Makes the table multi-tenant: the column, the query filter and the tenant check on save.</summary>
    public static void IsTenantOwned<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class
    {
        builder.IsMultiTenant();
        builder.Property<string>(Property).HasColumnName(Column).HasMaxLength(MaxLength).IsRequired();
    }

    /// <summary>
    /// The alternate key <c>(tenant_id, id)</c> that tenant tables point at, so the database itself refuses a row that
    /// references another tenant's record (AC-29.36).
    /// </summary>
    public static void IsReferencedWithinTenant<TEntity>(this EntityTypeBuilder<TEntity> builder, string table)
        where TEntity : class =>
        builder.HasAlternateKey(Property, "Id").HasName($"ak_{table}_tenant_id_id");

    /// <summary>
    /// Turns every foreign key between two tenant tables into <c>(tenant_id, x_id)</c> pointing at <c>(tenant_id, id)</c>.
    /// A nullable <c>x_id</c> still means "no reference" (the database skips a key with a NULL part), and a foreign key to
    /// the shared <c>document_types</c> table stays as it is. Runs once after every configuration, so a new foreign key
    /// needs no extra line; a referenced table without the alternate key fails at model build.
    /// </summary>
    public static void MakeForeignKeysTenantScoped(IMutableModel model)
    {
        foreach (var entity in model.GetEntityTypes().Where(IsOwned).ToList())
        {
            foreach (var foreignKey in entity.GetDeclaredForeignKeys().Where(key => IsOwned(key.PrincipalEntityType)).ToList())
            {
                var principalKey = foreignKey.PrincipalEntityType.FindKey(
                    [foreignKey.PrincipalEntityType.FindProperty(Property)!, foreignKey.PrincipalEntityType.FindProperty("Id")!])
                    ?? throw new InvalidOperationException(
                        $"{foreignKey.PrincipalEntityType.DisplayName()} is referenced by {entity.DisplayName()} and needs {nameof(IsReferencedWithinTenant)}.");
                foreignKey.SetProperties([entity.FindProperty(Property)!, .. foreignKey.Properties], principalKey);
            }
        }
    }

    public static bool IsOwned(IReadOnlyEntityType entity) => entity.FindProperty(Property) is not null;
}
