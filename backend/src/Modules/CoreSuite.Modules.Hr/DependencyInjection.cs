using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.ContractTemplates.CreateContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.ListContractTemplates;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PreviewContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PublishContractTemplateVersion;
using CoreSuite.Modules.Hr.Features.ContractTemplates.SetContractTemplateActive;
using CoreSuite.Modules.Hr.Features.Contracts.CancelContract;
using CoreSuite.Modules.Hr.Features.Contracts.CreateContract;
using CoreSuite.Modules.Hr.Features.Contracts.ListContracts;
using CoreSuite.Modules.Hr.Features.Contracts.SendContract;
using CoreSuite.Modules.Hr.Features.Contracts.SignContract;
using CoreSuite.Modules.Hr.Features.Dashboard.Activity;
using CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.Modules.Hr.Features.Dashboard.Setup;
using CoreSuite.Modules.Hr.Features.EmailOutbox.ListEmailOutbox;
using CoreSuite.Modules.Hr.Features.EmailOutbox.RetryEmail;
using CoreSuite.Modules.Hr.Features.EmailOutbox.RetryFailedEmails;
using CoreSuite.Modules.Hr.Features.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates.GetEmailTemplate;
using CoreSuite.Modules.Hr.Features.EmailTemplates.ListEmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates.PreviewEmailTemplate;
using CoreSuite.Modules.Hr.Features.EmailTemplates.ResetEmailTemplate;
using CoreSuite.Modules.Hr.Features.EmailTemplates.SendTestEmail;
using CoreSuite.Modules.Hr.Features.EmailTemplates.UpdateEmailTemplate;
using CoreSuite.Modules.Hr.Features.Employees.Offboarding;
using CoreSuite.Modules.Hr.Features.Employees.AssignSite;
using CoreSuite.Modules.Hr.Features.Employees.ListSensitiveViews;
using CoreSuite.Modules.Hr.Features.Employees.ShowPersonalDetails;
using CoreSuite.Modules.Hr.Features.Employees.EndAssignment;
using CoreSuite.Modules.Hr.Features.Employees.GetEmployee;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using CoreSuite.Modules.Hr.Features.Employees.Import.PreviewImport;
using CoreSuite.Modules.Hr.Features.Employees.Import.RunImport;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployeeChoices;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;
using CoreSuite.Modules.Hr.Features.Employees.UpdateRightToWork;
using CoreSuite.Modules.Hr.Features.Employees.UploadEmployeeDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.AssignHsDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.CreateHsDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.EmailHsLink;
using CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.ListEmployeeHsAcknowledgements;
using CoreSuite.Modules.Hr.Features.HsDocuments.ListHsDocuments;
using CoreSuite.Modules.Hr.Features.HsDocuments.PublishHsVersion;
using CoreSuite.Modules.Hr.Features.HsDocuments.RegenerateHsLink;
using CoreSuite.Modules.Hr.Features.HsDocuments.SetHsDocumentActive;
using CoreSuite.Modules.Hr.Features.HsPortal.AcknowledgeHsPortalItem;
using CoreSuite.Modules.Hr.Features.HsPortal.DownloadHsPortalContent;
using CoreSuite.Modules.Hr.Features.HsPortal.GetHsPortal;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Hr.Features.Sites.CreateSite;
using CoreSuite.Modules.Hr.Features.Sites.GetSite;
using CoreSuite.Modules.Hr.Features.Sites.ListSiteAssignments;
using CoreSuite.Modules.Hr.Features.Sites.ListSites;
using CoreSuite.Modules.Hr.Features.Sites.SetSiteActive;
using CoreSuite.Modules.Hr.Features.Sites.UpdateSite;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using CoreSuite.SharedKernel.Database;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static partial class DependencyInjection
{
    public static IServiceCollection AddHrModule(this IServiceCollection services)
    {
        services.AddScoped<AuditInterceptor>();
        // One instance for the whole application: EF Core compiles the row-reading part of it into its queries.
        services.AddSingleton<FieldEncryptionInterceptor>();
        // Sets the tenant on every connection the application opens, for the row-level security of the database (Slice 30).
        services.AddSingleton<TenantConnectionInterceptor>();
        services.AddDbContext<HrDbContext>((provider, options) =>
        {
            // Read lazily: the build-time OpenAPI export boots the app without a connection string.
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema));
            // Encryption first: a row it changes must still be seen, and stamped, by the audit interceptor.
            options.AddInterceptors(
                provider.GetRequiredService<FieldEncryptionInterceptor>(), provider.GetRequiredService<AuditInterceptor>(),
                provider.GetRequiredService<TenantConnectionInterceptor>());
        });

        services.AddSingleton<PortalLinkTenants>();

        // Site slices. Validators are found by ValidateRequestAttribute through IValidator<TRequest>.
        services.AddSingleton<IValidator<CreateSiteRequest>, CreateSiteValidator>();
        services.AddSingleton<IValidator<UpdateSiteRequest>, UpdateSiteValidator>();
        services.AddScoped<ListSitesHandler>();
        services.AddScoped<GetSiteHandler>();
        services.AddScoped<ListSiteAssignmentsHandler>();
        services.AddScoped<CreateSiteHandler>();
        services.AddScoped<UpdateSiteHandler>();
        services.AddSingleton<IValidator<SetSiteActiveRequest>, SetSiteActiveValidator>();
        services.AddScoped<SetSiteActiveHandler>();

        AddCandidateSlices(services);
        AddBulkSlices(services);
        AddDataExports(services);

        // Employee slices.
        services.AddSingleton<IValidator<UpdateEmployeeRequest>, UpdateEmployeeValidator>();
        services.AddScoped<ListEmployeesHandler>();
        services.AddScoped<ListEmployeeChoicesHandler>();
        services.AddScoped<GetEmployeeHandler>();
        services.AddScoped<UpdateEmployeeHandler>();
        services.AddSingleton<IValidator<UpdateRightToWorkRequest>, UpdateRightToWorkValidator>();
        services.AddSingleton<IValidator<ShowEmployeePersonalDetailsRequest>, ShowEmployeePersonalDetailsValidator>();
        services.AddScoped<UpdateRightToWorkHandler>();
        services.AddScoped<ShowEmployeePersonalDetailsHandler>();
        services.AddScoped<ListEmployeeSensitiveViewsHandler>();
        services.AddSingleton<IValidator<UploadEmployeeDocumentRequest>, UploadEmployeeDocumentValidator>();
        services.AddScoped<UploadEmployeeDocumentHandler>();
        services.AddSingleton<IValidator<AssignSiteRequest>, AssignSiteValidator>();
        services.AddSingleton<IValidator<EndAssignmentRequest>, EndAssignmentValidator>();
        services.AddScoped<AssignSiteHandler>();
        services.AddScoped<EndAssignmentHandler>();
        services.AddSingleton<IValidator<StartOffboardingRequest>, StartOffboardingValidator>();
        services.AddScoped<StartOffboardingHandler>();
        services.AddScoped<CompleteOffboardingHandler>();
        services.AddScoped<CancelOffboardingHandler>();
        services.AddSingleton<IValidator<ChangeLastDayRequest>, ChangeLastDayValidator>();
        services.AddScoped<ChangeLastDayHandler>();
        services.AddSingleton<IValidator<PreviewImportRequest>, PreviewImportValidator>();
        services.AddSingleton(_ => new OfficeParsing(TimeSpan.FromSeconds(15)));
        services.AddScoped<ImportPlanner>();
        services.AddScoped<PreviewImportHandler>();
        services.AddSingleton<IValidator<RunImportRequest>, RunImportValidator>();
        services.AddScoped<RunImportHandler>();

        // Dashboard slices (read only).
        services.AddScoped<DashboardOverviewHandler>();
        services.AddScoped<AttentionCountsHandler>();
        services.AddScoped<RecentActivityHandler>();
        services.AddScoped<SetupStatusHandler>();

        // Contract slices.
        services.AddSingleton<IValidator<CreateContractRequest>, CreateContractValidator>();
        services.AddSingleton<IValidator<SignContractRequest>, SignContractValidator>();
        services.AddScoped<ListContractsHandler>();
        services.AddScoped<CreateContractHandler>();
        services.AddScoped<CancelContractHandler>();
        services.AddScoped<SendContractHandler>();
        services.AddScoped<SignContractHandler>();

        // Contract template slices.
        services.AddSingleton<IValidator<CreateContractTemplateRequest>, CreateContractTemplateValidator>();
        services.AddSingleton<IValidator<PublishContractTemplateVersionRequest>, PublishContractTemplateVersionValidator>();
        services.AddSingleton<IValidator<PreviewContractTemplateRequest>, PreviewContractTemplateValidator>();
        services.AddScoped<ListContractTemplatesHandler>();
        services.AddScoped<GetContractTemplateHandler>();
        services.AddScoped<CreateContractTemplateHandler>();
        services.AddScoped<PublishContractTemplateVersionHandler>();
        services.AddScoped<SetContractTemplateActiveHandler>();
        services.AddScoped<PreviewContractTemplateHandler>();

        // H&S document slices.
        services.AddSingleton<IValidator<CreateHsDocumentRequest>, CreateHsDocumentValidator>();
        services.AddSingleton<IValidator<PublishHsVersionRequest>, PublishHsVersionValidator>();
        services.AddScoped<ListHsDocumentsHandler>();
        services.AddScoped<GetHsDocumentHandler>();
        services.AddScoped<CreateHsDocumentHandler>();
        services.AddScoped<PublishHsVersionHandler>();
        services.AddScoped<SetHsDocumentActiveHandler>();
        services.AddSingleton<IValidator<AssignHsDocumentRequest>, AssignHsDocumentValidator>();
        services.AddScoped<AssignHsDocumentHandler>();
        services.AddScoped<ListEmployeeHsAcknowledgementsHandler>();
        services.AddScoped<HsLinkService>();
        services.AddScoped<RegenerateHsLinkHandler>();
        services.AddScoped<EmailHsLinkHandler>();

        // Public H&S link slices.
        services.AddScoped<GetHsPortalHandler>();
        services.AddScoped<DownloadHsPortalContentHandler>();
        services.AddScoped<AcknowledgeHsPortalItemHandler>();

        services.AddScoped<ListEmailOutboxHandler>();
        services.AddScoped<RetryEmailHandler>();
        services.AddScoped<RetryFailedEmailsHandler>();

        // Email template slices.
        services.AddSingleton<IValidator<UpdateEmailTemplateRequest>, UpdateEmailTemplateValidator>();
        services.AddSingleton<IValidator<EmailTemplateDraftRequest>, EmailTemplateDraftValidator>();
        services.AddScoped<ListEmailTemplatesHandler>();
        services.AddScoped<GetEmailTemplateHandler>();
        services.AddScoped<UpdateEmailTemplateHandler>();
        services.AddScoped<PreviewEmailTemplateHandler>();
        services.AddScoped<SendTestEmailHandler>();
        services.AddScoped<ResetEmailTemplateHandler>();
        services.AddScoped<ITenantSetup, TenantSetup>();
        services.AddScoped<TenantMail>();

        // Email outbox: the background sender and the processor it calls every few seconds.
        services.AddScoped<OnboardingCompleteSender>();
        services.AddScoped<EmailOutboxProcessor>();
        services.AddSingleton<EmailOutboxTurns>();
        services.AddHostedService<EmailOutboxWorker>();

        return services;
    }

    /// <summary>
    /// Applies pending migrations of the <c>hr</c> schema (which also seed the document types), grants the application role its tables,
    /// then, for every tenant in its own scope, adds the email templates it lacks, fills the email fingerprints of rows that predate
    /// them and fails interrupted exports. All of it runs with the owner's connection (Slice 30); the application itself never does.
    /// Synchronous on purpose: no request is served before it is done, and a duplicate employee email stops it, naming the ids.
    /// </summary>
    public static async Task InitializeHrModuleAsync(this IServiceProvider services)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        IReadOnlyList<string> tenantIds;
        await using (var scope = services.CreateAsyncScope())
        {
            // Needs no tenant: a migration changes the schema, not a tenant's rows.
            var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
            db.UseOwnerConnection(configuration);
            await db.Database.MigrateAsync();
            await DatabaseRoleSetup.GrantAsync(configuration, HrDbContext.Schema, [PortalLinkTenants.Function, "delete_due_tenant(text)"], ["sensitive_views"], ["data_exports", "audit_logs"], [new TableRights("deleted_files", "SELECT, DELETE")]);
        }

        await using (var scope = services.CreateAsyncScope())
        {
            tenantIds = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListIdsAsync(CancellationToken.None);
        }

        foreach (var tenantId in tenantIds)
        {
            await TenantScope.RunAsync(services, tenantId, async provider =>
            {
                var db = provider.GetRequiredService<HrDbContext>();
                db.UseOwnerConnection(configuration);
                await EmailTemplateSeeder.SeedAsync(db, CancellationToken.None);
                await EmailFingerprintBackfill.RunAsync(db, provider.GetRequiredService<IFieldProtector>(), CancellationToken.None);
                await FailInterruptedExportsAsync(db);
            });
        }
    }
}
