using System.Data.Common;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Identity.Export;

/// <summary>The account and membership side of the data export (slice 51).</summary>
public sealed class DataExportMembers(
    UserManager<IdentityUser<Guid>> users, IdentityDbContext db, TenantAccessGuard guard, AuthenticatorCodeCheck codes, AccountEmailChannel emails,
    IServiceScopeFactory scopes)
    : IDataExportMembers
{
    public async Task<ExportConfirmation> ConfirmAsync(Guid userId, string code, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new InvalidOperationException("The signed-in account does not exist.");
        var result = await codes.CheckAsync(user, code);
        return new ExportConfirmation(result, result == ExportCodeResult.Confirmed ? await users.GetSecurityStampAsync(user) : string.Empty);
    }

    public Task<string?> SecurityStampAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.SecurityStamp).SingleOrDefaultAsync(ct);

    public async Task<bool> MayExportAsync(Guid userId, string tenantId, CancellationToken ct)
    {
        var access = await guard.CheckAsync(userId.ToString(), tenantId, ct, forExport: true);
        return access.IsSuccess && access.Value.Permissions.Contains(PermissionKey.CompanyDataExport);
    }

    public async Task<bool> LockCompanyAsync(string tenantId, DbTransaction transaction, CancellationToken ct)
    {
        // A context of its own that only lends its command pipeline: connection and transaction stay the caller's.
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        context.Database.SetDbConnection(transaction.Connection);
        await context.Database.UseTransactionAsync(transaction, ct);
        return await context.LockCompanyForWriteAsync(tenantId, ct);
    }

    public async Task NotifyOwnersAsync(string tenantId, string requestedByEmail, DateTimeOffset at, CancellationToken ct)
    {
        var company = await db.Tenants.AsNoTracking().Where(tenant => tenant.Id == tenantId).Select(tenant => tenant.Name).SingleAsync(ct);
        var owners = await (
            from member in db.TenantMembers
            where member.TenantId == tenantId
            join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
            where role.SystemKey == SystemRole.Owner
            join user in db.Users on member.UserId equals user.Id
            select user.Email).ToListAsync(ct);
        foreach (var owner in owners.OfType<string>())
        {
            emails.Enqueue(AccountEmailTexts.DataExportStarted(owner, company, requestedByEmail, at));
        }
    }
}
