using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsPortal.GetHsPortal;

public sealed class GetHsPortalHandler(HrDbContext db, TenantMail tenantMail)
{
    public async Task<Result<HsPortalResponse>> HandleAsync(string token, CancellationToken ct)
    {
        var subject = await db.FindSubjectByTokenAsync(token, ct);
        if (HsPortalAccess.Denial(subject, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<HsPortalResponse>(denial);
        }

        // Rows are looked up by the employee the token resolved to, never by an id from the request.
        var rows = await db.VisibleRows(subject!.EmployeeId).ToListAsync(ct);
        var firstName = subject.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? subject.FullName;
        return Result.Success(new HsPortalResponse(firstName, subject.ExpiresAt, [.. rows.Select(HsPortalItemResponse.From)], await tenantMail.CompanyNameAsync(ct)));
    }
}
