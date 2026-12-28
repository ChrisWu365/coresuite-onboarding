using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>One health answer with the server's verdict on whether HR should follow it up (<see cref="HealthDeclarations.NeedsFollowUp"/>).</summary>
public sealed record HealthAnswerDetail(bool Yes, string? Details, bool NeedsFollowUp);

public sealed record HealthDetail(
    HealthAnswerDetail CommunicableIllness,
    HealthAnswerDetail SkinCondition,
    HealthAnswerDetail Allergies,
    HealthAnswerDetail ChillerFitness,
    HealthAnswerDetail ManualLifting)
{
    internal static HealthDetail? From(HealthDeclarations? declarations) => declarations is null ? null : new(
        Of(declarations, HealthQuestion.CommunicableIllness),
        Of(declarations, HealthQuestion.SkinCondition),
        Of(declarations, HealthQuestion.Allergies),
        Of(declarations, HealthQuestion.ChillerFitness),
        Of(declarations, HealthQuestion.ManualLifting));

    /// <summary>How many answers HR should follow up.</summary>
    internal int FollowUpCount() =>
        new[] { CommunicableIllness, SkinCondition, Allergies, ChillerFitness, ManualLifting }.Count(answer => answer.NeedsFollowUp);

    private static HealthAnswerDetail Of(HealthDeclarations declarations, HealthQuestion question)
    {
        var answer = declarations.Answer(question);
        return new(answer.Yes, answer.Details, HealthDeclarations.NeedsFollowUp(question, answer.Yes));
    }
}

/// <summary>
/// What the wizard collected beyond the personal details that were always there (date of birth, address, mobile phone
/// and emergency contact stay on the parent record). Everything is null until its step is saved. Shared by the
/// administrator's candidate detail and the candidate's own form.
/// </summary>
public sealed record OnboardingDetails(
    string? LegalFirstName,
    string? LegalMiddleName,
    string? LegalLastName,
    WorkRightsStatus? WorkRightsStatus,
    DateOnly? VisaExpiryDate,
    bool VisaExpired,
    string? IrdNumber,
    string? TaxCode,
    KiwiSaverStatus? KiwiSaverStatus,
    decimal? KiwiSaverRate,
    string? BankAccount,
    HealthDetail? Health)
{
    internal static OnboardingDetails From(Candidate candidate, DateTimeOffset now) => new(
        candidate.LegalFirstName,
        candidate.LegalMiddleName,
        candidate.LegalLastName,
        candidate.WorkRightsStatus,
        candidate.VisaExpiryDate,
        WorkRights.VisaExpiredOn(candidate.VisaExpiryDate, WorkCalendar.Today(now)),
        candidate.IrdNumber,
        candidate.TaxCode,
        candidate.KiwiSaverStatus,
        candidate.KiwiSaverRate,
        candidate.BankAccount,
        HealthDetail.From(candidate.HealthDeclarations));
}
