using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the employee tests: an employee made by activating a candidate, reading it, updating it.</summary>
internal static class EmployeeTestKit
{
    public const string EmployeesUrl = "/api/admin/employees";

    /// <summary>
    /// A complete valid update; individual tests override one property to break one rule. The email is unique per call:
    /// two employees may not share one (AC-03.33), and the database is shared by all tests.
    /// </summary>
    public static Dictionary<string, object?> ValidUpdate(string fullName = "Jane Doe-Smith") => new()
    {
        ["fullName"] = fullName,
        ["email"] = $"jane.smith-{Guid.NewGuid():N}@example.com",
        ["positionTitle"] = "Regional Manager",
        ["startDate"] = "2027-02-01",
        ["dateOfBirth"] = "1988-03-04",
        ["phone"] = "09 123 4567",
        ["address"] = "2 King Street, Wellington",
        ["emergencyContactName"] = "Sam Smith",
        ["emergencyContactPhone"] = "022 123 4567",
        ["emergencyContactRelationship"] = "Sibling",
        ["keepPersonalDetails"] = false,
    };

    /// <summary>An activated worker, made through the real flow (<see cref="ActivationKit.ActivateWorkerAsync"/>).</summary>
    public static Task<EmployeeResponse> NewEmployeeAsync(this ApiFactory factory, HttpClient admin) => factory.NewActiveEmployeeAsync(admin);

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, object body) =>
        client.PutAsJsonAsync($"{EmployeesUrl}/{id}", body);

    public static async Task<EmployeeDetail> GetDetailAsync(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync($"{EmployeesUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
    }

    public static Task<Employee> EmployeeAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.Employees.AsNoTracking().SingleAsync(employee => employee.Id == id));

    /// <summary>
    /// Every audit row of the employee, oldest first, including the ones the activation wrote when it created it (its own
    /// <c>EmployeeActivated</c>, the onboarding H&amp;S results and the H&amp;S it assigned).
    /// </summary>
    public static Task<List<AuditLog>> EmployeeAuditAllAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.EmployeeEntity && log.EntityId == id)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    /// <summary>
    /// The audit rows an admin action left on the employee, oldest first: everything after its activation. The activation writes
    /// the last of its rows on the candidate (<c>Activated</c>), so a test that counts "what my request wrote" starts from there.
    /// An employee that no candidate activated (a row from before Slice 17) has all its rows.
    /// </summary>
    public static async Task<List<AuditLog>> EmployeeAuditAsync(this ApiFactory factory, Guid id)
    {
        var all = await factory.EmployeeAuditAllAsync(id);
        var cutoff = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.CandidateEntity && log.Action == CandidateAuditActions.Activated && EF.Property<string?>(log, "FixedReason") == id.ToString())
            .Select(log => (DateTimeOffset?)log.OccurredAt).SingleOrDefaultAsync());
        return cutoff is { } at ? [.. all.Where(log => log.OccurredAt > at)] : all;
    }

    /// <summary>The raw stored value of one personal column of an employee row; the column names are a fixed list.</summary>
    public static async Task<string?> RawColumnAsync(this ApiFactory factory, Guid id, string column)
    {
        var row = await factory.QueryAsync(db => db.Database.SqlQuery<RawRow>($"""
            SELECT email AS "Email", date_of_birth AS "DateOfBirth", phone AS "Phone", address AS "Address",
                   emergency_contact_name AS "EmergencyContactName", emergency_contact_phone AS "EmergencyContactPhone",
                   emergency_contact_relationship AS "EmergencyContactRelationship",
                   ird_number AS "IrdNumber", bank_account AS "BankAccount", tax_code AS "TaxCode",
                   kiwisaver_status AS "KiwiSaverStatus", kiwisaver_rate AS "KiwiSaverRate",
                   work_rights_status AS "WorkRightsStatus", visa_expiry_date AS "VisaExpiryDate"
            FROM hr.employees WHERE id = {id}
            """).SingleAsync());
        return column switch
        {
            "email" => row.Email,
            "date_of_birth" => row.DateOfBirth,
            "phone" => row.Phone,
            "address" => row.Address,
            "emergency_contact_name" => row.EmergencyContactName,
            "emergency_contact_phone" => row.EmergencyContactPhone,
            "emergency_contact_relationship" => row.EmergencyContactRelationship,
            "ird_number" => row.IrdNumber,
            "bank_account" => row.BankAccount,
            "tax_code" => row.TaxCode,
            "kiwisaver_status" => row.KiwiSaverStatus,
            "kiwisaver_rate" => row.KiwiSaverRate,
            "work_rights_status" => row.WorkRightsStatus,
            "visa_expiry_date" => row.VisaExpiryDate,
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Not an encrypted employee column."),
        };
    }

    // Property names must match the selected column names for SqlQuery to bind them.
    private sealed record RawRow(
        string Email,
        string? DateOfBirth,
        string? Phone,
        string? Address,
        string? EmergencyContactName,
        string? EmergencyContactPhone,
        string? EmergencyContactRelationship,
        string? IrdNumber,
        string? BankAccount,
        string? TaxCode,
        string? KiwiSaverStatus,
        string? KiwiSaverRate,
        string? WorkRightsStatus,
        string? VisaExpiryDate);
}
