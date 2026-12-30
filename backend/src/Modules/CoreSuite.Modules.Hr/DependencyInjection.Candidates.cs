using CoreSuite.Modules.Hr.Features.Candidates.CloseCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.CorrectInvitation;
using CoreSuite.Modules.Hr.Features.CandidatePortal.ConfirmRead;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadHsAcknowledgement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadInductionPdf;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetInduction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignInduction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitQuiz;
using CoreSuite.Modules.Hr.Features.Candidates.DownloadHsAcknowledgement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadSignedAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetAgreement;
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
using CoreSuite.Modules.Hr.Features.Candidates.Activate;
using CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.Modules.Hr.Features.Candidates.ListSensitiveViews;
using CoreSuite.Modules.Hr.Features.Candidates.NextToActivate;
using CoreSuite.Modules.Hr.Features.Candidates.ShowDetails;
using CoreSuite.Modules.Hr.Features.Candidates.Approve;
using CoreSuite.Modules.Hr.Features.Candidates.RegenerateLink;
using CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;
using CoreSuite.Modules.Hr.Features.Candidates.UploadDocument;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static partial class DependencyInjection
{
    private static void AddCandidateSlices(IServiceCollection services)
    {
        // Candidate slices.
        services.AddSingleton<IValidator<CreateCandidateRequest>, CreateCandidateValidator>();
        services.AddSingleton<IValidator<RegenerateLinkRequest>, RegenerateLinkValidator>();
        services.AddScoped<CandidateLinkService>();
        services.AddScoped<ListCandidatesHandler>();
        services.AddScoped<GetCandidateHandler>();
        services.AddScoped<ShowCandidatePersonalDetailsHandler>();
        services.AddScoped<ShowCandidateHealthDetailsHandler>();
        services.AddScoped<ShowCandidatePayRateHandler>();
        services.AddScoped<ListCandidateSensitiveViewsHandler>();
        services.AddScoped<CreateCandidateHandler>();
        services.AddScoped<RegenerateLinkHandler>();

        // Candidate review slices, the admin upload for a candidate and the conversion to an employee.
        services.AddSingleton<IValidator<RequestChangesRequest>, RequestChangesValidator>();
        services.AddSingleton<IValidator<CloseCandidateRequest>, CloseCandidateValidator>();
        services.AddSingleton<IValidator<CorrectInvitationRequest>, CorrectInvitationValidator>();
        services.AddSingleton<IValidator<AdminUploadDocumentRequest>, AdminUploadDocumentValidator>();
        services.AddScoped<RequestChangesHandler>();
        services.AddSingleton<IValidator<ApproveRequest>, ApproveValidator>();
        services.AddScoped<AgreementGenerator>();
        services.AddScoped<ApproveHandler>();
        services.AddScoped<CloseCandidateHandler>();
        services.AddScoped<CorrectInvitationHandler>();
        services.AddScoped<AdminUploadDocumentHandler>();
        services.AddScoped<CandidateActivation>();
        services.AddScoped<ActivateCandidateHandler>();
        services.AddScoped<NextToActivateHandler>();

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
        services.AddScoped<GetAgreementHandler>();
        services.AddScoped<DownloadAgreementHandler>();
        services.AddScoped<SignAgreementHandler>();
        services.AddScoped<DownloadSignedAgreementHandler>();
        services.AddScoped<GetInductionHandler>();
        services.AddScoped<DownloadInductionPdfHandler>();
        services.AddScoped<SubmitQuizHandler>();
        services.AddScoped<ConfirmReadHandler>();
        services.AddScoped<SignInductionHandler>();
        services.AddScoped<DownloadHsAcknowledgementHandler>();
        services.AddScoped<DownloadCandidateHsAcknowledgementHandler>();
        services.AddScoped<ResendLinkHandler>();
        services.AddScoped<UploadCandidateDocumentHandler>();
        services.AddScoped<SubmitCandidateHandler>();
        services.AddScoped<DownloadDocumentHandler>();
    }
}
