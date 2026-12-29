using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity;

/// <summary>Users, roles and the OpenIddict stores (registered via <c>UseOpenIddict</c>), all in the <c>identity</c> schema.</summary>
public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "identity";

    /// <summary>Why a change or delete of a system role is refused, whoever asks (AC-31.2).</summary>
    public static readonly Error SystemRoleLocked = new(
        ErrorKind.Conflict, "system_role_locked", "A system role cannot be changed or deleted.");

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantDeletion> TenantDeletions => Set<TenantDeletion>();

    public DbSet<TenantMember> TenantMembers => Set<TenantMember>();

    public DbSet<TenantRole> TenantRoles => Set<TenantRole>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<AuthenticatorStep> AuthenticatorSteps => Set<AuthenticatorStep>();

    public DbSet<PlatformAdmin> PlatformAdmins => Set<PlatformAdmin>();

    public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RefuseSystemRoleChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RefuseSystemRoleChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
    }

    // A system role is created with its tenant and never touched again. Judged by the original key, so nothing can first turn it into a custom role.
    private void RefuseSystemRoleChanges()
    {
        if (ChangeTracker.Entries<TenantRole>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted && entry.Property(role => role.SystemKey).OriginalValue is not null))
        {
            throw new DomainException(SystemRoleLocked);
        }
    }
}
