using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using CoreSuite.Modules.Hr.Features.Candidates.ListReadyIds;
using CoreSuite.Modules.Hr.Features.Employees.BulkAssignSite;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployeeIds;
using CoreSuite.Modules.Hr.Features.HsDocuments.BulkAssignHsDocuments;
using CoreSuite.Modules.Hr.Features.HsDocuments.BulkEmailHsLinks;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static partial class DependencyInjection
{
    // The actions on many employees (slice 53) and many candidates (slice 62) at once.
    private static void AddBulkSlices(IServiceCollection services)
    {
        services.AddScoped<ListEmployeeIdsHandler>();
        services.AddSingleton<IValidator<BulkAssignSiteRequest>, BulkAssignSiteValidator>();
        services.AddScoped<BulkAssignSiteHandler>();
        services.AddSingleton<IValidator<BulkAssignHsDocumentsRequest>, BulkAssignHsDocumentsValidator>();
        services.AddScoped<BulkAssignHsDocumentsHandler>();
        services.AddSingleton<IValidator<BulkEmailHsLinksRequest>, BulkEmailHsLinksValidator>();
        services.AddScoped<BulkEmailHsLinksHandler>();
        services.AddScoped<ListReadyCandidateIdsHandler>();
        services.AddSingleton<IValidator<BulkActivateRequest>, BulkActivateValidator>();
        services.AddScoped<BulkActivateHandler>();
        services.AddSingleton<BulkActivationLimits>();
    }
}
