using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>Why the candidate may work in New Zealand.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WorkRightsStatus>))]
public enum WorkRightsStatus
{
    NzCitizen,
    AuCitizen,
    NzResident,
    WorkVisa,
    StudentVisa,
}

public static class WorkRights
{
    /// <summary>Only the two visa statuses end on a date; for the others no expiry date is accepted.</summary>
    public static bool RequiresVisaExpiry(WorkRightsStatus status) => status is WorkRightsStatus.WorkVisa or WorkRightsStatus.StudentVisa;

    /// <summary>Whether the visa has expired on <paramref name="day"/>: on the expiry date itself it is still valid.</summary>
    internal static bool VisaExpiredOn(DateOnly? visaExpiryDate, DateOnly day) => visaExpiryDate is { } expiry && expiry < day;

    /// <summary>The problem with the status / expiry pair, or null. <paramref name="today"/> is a New Zealand calendar day.</summary>
    internal static Error? CheckExpiry(WorkRightsStatus status, DateOnly? visaExpiryDate, DateOnly today)
    {
        if (!RequiresVisaExpiry(status))
        {
            return visaExpiryDate is null
                ? null
                : OnboardingErrors.Invalid("visaExpiryDate", "A visa expiry date applies only to work and student visas.");
        }

        if (visaExpiryDate is not { } expiry)
        {
            return OnboardingErrors.Invalid("visaExpiryDate", "Visa expiry date is required.");
        }

        return VisaExpiredOn(expiry, today) ? OnboardingErrors.Invalid("visaExpiryDate", "Visa expiry date must be today or later.") : null;
    }
}
