using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>
/// The predefined templates; only these exist because only these emails are sent. Stored as the name
/// (<c>email_templates.key</c>).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmailTemplateKey>))]
public enum EmailTemplateKey
{
    /// <summary>The candidate's personal submission link.</summary>
    Invitation,

    /// <summary>The unsigned contract PDF emailed to the employee.</summary>
    ContractNotification,

    /// <summary>The employee's personal H&amp;S acknowledgement link.</summary>
    HsNotification,

    /// <summary>The new personal link a candidate asked for after the previous one expired.</summary>
    LinkResent,

    /// <summary>The personal link a candidate continues with once HR has approved the details and the agreement is ready to read.</summary>
    AgreementReady,

    /// <summary>The confirmation sent to a candidate after signing the agreement, with the sealed copy attached.</summary>
    AgreementSigned,

    /// <summary>The email sent to a candidate after the signed H&amp;S induction, with the signed documents attached.</summary>
    OnboardingComplete,

    /// <summary>HR's request that the candidate correct their details, with the reason and a new personal link.</summary>
    ChangesRequested,

    /// <summary>The layout around every email: the greeting and signature lines, with the email's own text as <c>{{Content}}</c>. Has no subject.</summary>
    Default,
}
