using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using CoreSuite.Modules.Hr.Features.CandidatePortal.ResendLink;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveHealth;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveIdentity;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveRightToWork;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveTaxAndBank;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.ConvertToEmployee;
using CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.Modules.Hr.Features.Candidates.Approve;
using CoreSuite.Modules.Hr.Features.Candidates.RegenerateLink;
using CoreSuite.Modules.Hr.Features.Candidates.Reject;
using CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;
using CoreSuite.Modules.Hr.Features.Candidates.StartReview;
using CoreSuite.Modules.Hr.Features.Candidates.UploadDocument;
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
using CoreSuite.Modules.Hr.Features.Dashboard.Onboarding;
using CoreSuite.Modules.Hr.Features.Dashboard.ReviewQueue;
using CoreSuite.Modules.Hr.Features.Dashboard.SiteHeadcount;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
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
using CoreSuite.Modules.Hr.Features.Employees.ActivateEmployee;
using CoreSuite.Modules.Hr.Features.Employees.Offboarding;
using CoreSuite.Modules.Hr.Features.Employees.AssignSite;
using CoreSuite.Modules.Hr.Features.Employees.EndAssignment;
using CoreSuite.Modules.Hr.Features.Employees.GetEmployee;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;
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
using CoreSuite.Modules.Hr.Features.Sites.CreateSite;
using CoreSuite.Modules.Hr.Features.Sites.GetSite;
using CoreSuite.Modules.Hr.Features.Sites.ListSiteAssignments;
using CoreSuite.Modules.Hr.Features.Sites.ListSites;
using CoreSuite.Modules.Hr.Features.Sites.SetSiteActive;
using CoreSuite.Modules.Hr.Features.Sites.UpdateSite;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static class DependencyInjection
{
    public static IServiceCollection AddHrModule(this IServiceCollection services)
    {
        services.AddScoped<AuditInterceptor>();
        // One instance for the whole application: EF Core compiles the row-reading part of it into its queries.
        services.AddSingleton<FieldEncryptionInterceptor>();
        services.AddDbContext<HrDbContext>((provider, options) =>
        {
            // Read lazily: the build-time OpenAPI export boots the app without a connection string.
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema));
            // Encryption first: a row it changes must still be seen, and stamped, by the audit interceptor.
            options.AddInterceptors(
                provider.GetRequiredService<FieldEncryptionInterceptor>(), provider.GetRequiredService<AuditInterceptor>());
        });

        // Site slices. Validators are found by ValidateRequestAttribute through IValidator<TRequest>.
        services.AddSingleton<IValidator<CreateSiteRequest>, CreateSiteValidator>();
        services.AddSingleton<IValidator<UpdateSiteRequest>, UpdateSiteValidator>();
        services.AddScoped<ListSitesHandler>();
        services.AddScoped<GetSiteHandler>();
        services.AddScoped<ListSiteAssignmentsHandler>();
        services.AddScoped<CreateSiteHandler>();
        services.AddScoped<UpdateSiteHandler>();
        services.AddScoped<SetSiteActiveHandler>();

        // Candidate slices.
        services.AddSingleton<IValidator<CreateCandidateRequest>, CreateCandidateValidator>();
        services.AddSingleton<IValidator<RegenerateLinkRequest>, RegenerateLinkValidator>();
        services.AddScoped<CandidateLinkService>();
        services.AddScoped<ListCandidatesHandler>();
        services.AddScoped<GetCandidateHandler>();
        services.AddScoped<CreateCandidateHandler>();
        services.AddScoped<RegenerateLinkHandler>();

        // Candidate review slices, the admin upload for a candidate and the conversion to an employee.
        services.AddSingleton<IValidator<RequestChangesRequest>, RequestChangesValidator>();
        services.AddSingleton<IValidator<RejectRequest>, RejectValidator>();
        services.AddSingleton<IValidator<AdminUploadDocumentRequest>, AdminUploadDocumentValidator>();
        services.AddScoped<CandidateReviewRunner>();
        services.AddScoped<StartReviewHandler>();
        services.AddScoped<RequestChangesHandler>();
        services.AddScoped<ApproveHandler>();
        services.AddScoped<RejectHandler>();
        services.AddScoped<AdminUploadDocumentHandler>();
        services.AddScoped<ConvertCandidateHandler>();

        // Public candidate portal (secret link) and document slices.
        services.AddSingleton<IValidator<UploadCandidateDocumentRequest>, UploadCandidateDocumentValidator>();
        services.AddSingleton<IValidator<SaveIdentityRequest>, SaveIdentityValidator>();
        services.AddSingleton<IValidator<SaveRightToWorkRequest>, SaveRightToWorkValidator>();
        services.AddSingleton<IValidator<SaveTaxAndBankRequest>, SaveTaxAndBankValidator>();
        services.AddSingleton<IValidator<SaveHealthRequest>, SaveHealthValidator>();
        services.AddScoped<PortalStepSaver>();
        services.AddScoped<SaveIdentityHandler>();
        services.AddScoped<SaveRightToWorkHandler>();
        services.AddScoped<SaveTaxAndBankHandler>();
        services.AddScoped<SaveHealthHandler>();
        services.AddScoped<GetCandidateFormHandler>();
        services.AddScoped<GetCandidateSummaryHandler>();
        services.AddScoped<ResendLinkHandler>();
        services.AddScoped<UploadCandidateDocumentHandler>();
        services.AddScoped<SubmitCandidateHandler>();
        services.AddScoped<DownloadDocumentHandler>();

        // Employee slices.
        services.AddSingleton<IValidator<UpdateEmployeeRequest>, UpdateEmployeeValidator>();
        services.AddScoped<ListEmployeesHandler>();
        services.AddScoped<GetEmployeeHandler>();
        services.AddScoped<UpdateEmployeeHandler>();
        services.AddSingleton<IValidator<UploadEmployeeDocumentRequest>, UploadEmployeeDocumentValidator>();
        services.AddScoped<UploadEmployeeDocumentHandler>();
        services.AddSingleton<IValidator<AssignSiteRequest>, AssignSiteValidator>();
        services.AddSingleton<IValidator<EndAssignmentRequest>, EndAssignmentValidator>();
        services.AddScoped<AssignSiteHandler>();
        services.AddScoped<EndAssignmentHandler>();
        services.AddSingleton<IValidator<ActivateEmployeeRequest>, ActivateEmployeeValidator>();
        services.AddScoped<ActivateEmployeeHandler>();
        services.AddSingleton<IValidator<StartOffboardingRequest>, StartOffboardingValidator>();
        services.AddScoped<StartOffboardingHandler>();
        services.AddScoped<CompleteOffboardingHandler>();

        // Dashboard slices (read only).
        services.AddScoped<ReviewQueueHandler>();
        services.AddScoped<OnboardingHandler>();
        services.AddScoped<SiteHeadcountHandler>();
        services.AddScoped<RecentActivityHandler>();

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

        // Email outbox: the background sender and the processor it calls every few seconds.
        services.AddScoped<EmailOutboxProcessor>();
        services.AddHostedService<EmailOutboxWorker>();

        return services;
    }

    /// <summary>
    /// Applies pending migrations of the <c>hr</c> schema (which also seed the document types), then fills the email
    /// fingerprints of rows that predate them. Synchronous on purpose: no request is served before it is done, and a
    /// duplicate employee email stops the application with a message naming the employee ids.
    /// </summary>
    public static async Task InitializeHrModuleAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await db.Database.MigrateAsync();
        await EmailTemplateSeeder.SeedAsync(db, CancellationToken.None);
        await EmailFingerprintBackfill.RunAsync(db, scope.ServiceProvider.GetRequiredService<IFieldProtector>(), CancellationToken.None);
    }
}
