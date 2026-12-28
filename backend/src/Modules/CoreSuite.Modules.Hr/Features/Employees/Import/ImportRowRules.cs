using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;
using CoreSuite.Modules.Hr.Sites;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// The rules of a row that need no lookup: those of the employee form, so the form and the import share one definition, and
/// those of the dates and the site. A column that could not be read already has its error and gets no second one.
/// </summary>
internal static class ImportRowRules
{
    private static readonly DateOnly EarliestStart = new(1950, 1, 1);

    private static readonly Dictionary<string, ImportColumn> FormFields = new()
    {
        [nameof(UpdateEmployeeRequest.FullName)] = ImportColumn.FullName,
        [nameof(UpdateEmployeeRequest.Email)] = ImportColumn.Email,
        [nameof(UpdateEmployeeRequest.PositionTitle)] = ImportColumn.PositionTitle,
        [nameof(UpdateEmployeeRequest.DateOfBirth)] = ImportColumn.DateOfBirth,
        [nameof(UpdateEmployeeRequest.Phone)] = ImportColumn.Phone,
        [nameof(UpdateEmployeeRequest.Address)] = ImportColumn.Address,
        [nameof(UpdateEmployeeRequest.EmergencyContactName)] = ImportColumn.EmergencyContactName,
        [nameof(UpdateEmployeeRequest.EmergencyContactPhone)] = ImportColumn.EmergencyContactPhone,
        [nameof(UpdateEmployeeRequest.EmergencyContactRelationship)] = ImportColumn.EmergencyContactRelationship,
    };

    public static ImportDraft Check(ImportCandidateRow row, IValidator<UpdateEmployeeRequest> form, DateOnly today)
    {
        var draft = new ImportDraft(row, row.Problems);
        var result = form.Validate(new UpdateEmployeeRequest(
            row.FullName ?? string.Empty, row.Email ?? string.Empty, row.PositionTitle ?? string.Empty, row.StartDate, row.DateOfBirth,
            row.Phone, row.Address, row.EmergencyContactName, row.EmergencyContactPhone, row.EmergencyContactRelationship,
            KeepPersonalDetails: false));
        var unreadable = row.Problems.Where(problem => !problem.IsWarning).Select(problem => problem.Column).ToHashSet();
        foreach (var failure in result.Errors)
        {
            var column = FormFields[failure.PropertyName];
            if (!unreadable.Contains(column))
            {
                draft.Error(column, failure.ErrorMessage);
            }
        }

        CheckStartDate(draft, today);
        CheckSite(draft, today);
        return draft;
    }

    private static void CheckStartDate(ImportDraft draft, DateOnly today)
    {
        if (draft.Values.StartDate is not { } start)
        {
            if (!draft.HasError(ImportColumn.StartDate))
            {
                draft.Error(ImportColumn.StartDate, "Start date is required.");
            }
        }
        else if (start > today)
        {
            draft.Error(ImportColumn.StartDate, Employee.ImportNotStarted.Message);
        }
        else if (start < EarliestStart)
        {
            draft.Error(ImportColumn.StartDate, "Start date must not be before 1950.");
        }
    }

    private static void CheckSite(ImportDraft draft, DateOnly today)
    {
        var row = draft.Values;
        if (row.SiteName?.Length > Site.NameMaxLength)
        {
            draft.Error(ImportColumn.SiteName, $"Site must be at most {Site.NameMaxLength} characters.");
        }

        if (row.SiteStartDate is not { } siteStart)
        {
            return;
        }

        if (row.SiteName is null && !draft.HasError(ImportColumn.SiteName))
        {
            draft.Error(ImportColumn.SiteStartDate, "Site start date has no site: fill in the site or remove the date.");
        }
        else if (siteStart < row.StartDate)
        {
            draft.Error(ImportColumn.SiteStartDate, "Site start date is before the start date.");
        }
        else if (siteStart > today)
        {
            draft.Error(ImportColumn.SiteStartDate, "Site start date is after today.");
        }
    }
}
