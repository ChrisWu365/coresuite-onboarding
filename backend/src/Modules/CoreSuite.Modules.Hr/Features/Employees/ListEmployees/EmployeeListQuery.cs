using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployees;

/// <summary>The query of the employee list: the filters, the search, the order and the page.</summary>
public sealed class EmployeeListQuery : EmployeeListFilter
{
    /// <summary>The page, from 1 (the default) to 1,000,000.</summary>
    [FromQuery(Name = "page")]
    public int Page { get; set; } = 1;
}

/// <summary>Which employees, in which order. Every member is optional and they are combined with AND.</summary>
public class EmployeeListFilter
{
    // Status names only: the default enum binding would also take numbers, defined or not.
    /// <summary>Only employees in this status.</summary>
    [FromQuery(Name = "lifecycleStatus"), ModelBinder<EnumNameModelBinder<LifecycleStatus>>]
    public LifecycleStatus? LifecycleStatus { get; set; }

    /// <summary>Only employees with an active assignment at this site today.</summary>
    [FromQuery(Name = "siteId")]
    public Guid? SiteId { get; set; }

    /// <summary>Only the people a dashboard task counts.</summary>
    [FromQuery(Name = "task"), ModelBinder<EnumNameModelBinder<EmployeeTask>>]
    public EmployeeTask? Task { get; set; }

    /// <summary>Only employees who are not <c>Inactive</c>.</summary>
    [FromQuery(Name = "currentOnly")]
    public bool CurrentOnly { get; set; }

    /// <summary>Only employees with no active site assignment today.</summary>
    [FromQuery(Name = "withoutSite")]
    public bool WithoutSite { get; set; }

    /// <summary>A part of the name or position, or a whole email address. At most 254 characters after trimming.</summary>
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    /// <summary>The order; <c>Newest</c> when absent.</summary>
    [FromQuery(Name = "sort"), ModelBinder<EnumNameModelBinder<EmployeeSort>>]
    public EmployeeSort? Sort { get; set; }
}
