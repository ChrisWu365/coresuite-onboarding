using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Setup;

/// <summary>
/// Which set-up steps are done, worked out from the data on every read (AC-48.4). A part the member may not know is <c>null</c>
/// and not queried.
/// </summary>
public sealed class SetupStatusHandler(HrDbContext db, ICurrentMember member)
{
    public async Task<SetupStatusResponse> HandleAsync(CancellationToken ct)
    {
        // Whoever may invite is told about the template and the H&S document: the invitation depends on them (AC-48.3, AC-48.6).
        var invites = member.Has(PermissionKey.CandidatesManage);
        return new SetupStatusResponse(
            invites || member.Has(PermissionKey.ContractTemplatesManage)
                ? await db.ContractTemplates.AsNoTracking().AnyAsync(template => template.IsActive, ct)
                : null,
            invites || member.Has(PermissionKey.HsManage)
                ? await db.HsDocuments.AsNoTracking().AnyAsync(HsDocument.IsActiveMandatory, ct)
                : null,
            member.Has(PermissionKey.SitesManage) ? await db.Sites.AsNoTracking().AnyAsync(site => site.IsActive, ct) : null,
            // Any candidate, also a closed one: the step is about having invited once. A company that started with an import
            // has employees instead (AC-54.34), which count only for a member who may read them (AC-48.21).
            invites
                ? await db.Candidates.AsNoTracking().AnyAsync(ct)
                    || (member.Has(PermissionKey.EmployeesRead) && await db.Employees.AsNoTracking().AnyAsync(ct))
                : null);
    }
}
