using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features.Employees;

/// <summary>What a bulk action does, or would do, for one person.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BulkOutcome>))]
public enum BulkOutcome
{
    /// <summary>The action applies to the person.</summary>
    Done,

    /// <summary>Already has the site, or every chosen H&amp;S document.</summary>
    AlreadyAssigned,

    /// <summary>Site only: the person's own start date is after the chosen one.</summary>
    StartsLater,

    /// <summary>Site only: the person has left.</summary>
    HasLeft,

    /// <summary>H&amp;S only: the person is offboarding or has left.</summary>
    NotEligible,

    /// <summary>Link emails only: an email with a link to the person is already waiting.</summary>
    EmailWaiting,

    /// <summary>Link emails only: the person got a new link, by email or copied, in the last 24 hours.</summary>
    LinkRecent,

    /// <summary>No employee of this company has the id.</summary>
    NotFound,
}

/// <summary>One person of a bulk action.</summary>
/// <param name="EmployeeId">The id that was sent.</param>
/// <param name="FullName">Full name; <c>null</c> when the outcome is <c>NotFound</c>.</param>
/// <param name="Outcome">What happens to this person.</param>
public sealed record BulkPerson(Guid EmployeeId, string? FullName, BulkOutcome Outcome);

/// <summary>The result of a bulk action, or with <c>validateOnly</c> what it would do.</summary>
/// <param name="DoneCount">People with the outcome <c>Done</c>.</param>
/// <param name="EmailCount">Link emails queued for the background sender; 0 for a site assignment.</param>
/// <param name="People">Every distinct id that was sent, once, by name; unknown ones last.</param>
public sealed record BulkResult(int DoneCount, int EmailCount, IReadOnlyList<BulkPerson> People);
