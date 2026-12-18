using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.SensitiveViews;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Requests to the show endpoints and reads of the log table, for the slice 41 tests.</summary>
internal static class SensitiveViewKit
{
    public static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    public static string CandidatePersonal(Guid id) => $"{CandidatesUrl}/{id}/personal-details";

    public static string CandidateHealth(Guid id) => $"{CandidatesUrl}/{id}/health-details";

    public static string CandidatePay(Guid id) => $"{CandidatesUrl}/{id}/pay-rate";

    public static string EmployeePersonal(Guid id) => $"{EmployeesUrl}/{id}/personal-details";

    public static string CandidateLog(Guid id, Guid? before = null) => $"{CandidatesUrl}/{id}/sensitive-views{Cursor(before)}";

    public static string EmployeeLog(Guid id, Guid? before = null) => $"{EmployeesUrl}/{id}/sensitive-views{Cursor(before)}";

    private static string Cursor(Guid? before) => before is { } id ? $"?before={id}" : string.Empty;

    public static Task<HttpResponseMessage> PostAsync(this HttpClient client, string url, object? body, params CoreSuite.SharedKernel.PermissionKey[] without) =>
        client.SendWithoutAsync(HttpMethod.Post, url, without, body);

    /// <summary>Every entry of a candidate or an employee, oldest first.</summary>
    public static Task<List<SensitiveView>> ViewsOfCandidateAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.SensitiveViews.AsNoTracking().Where(view => view.CandidateId == candidateId).OrderBy(view => view.ViewedAt).ThenBy(view => view.Id).ToListAsync());

    public static Task<List<SensitiveView>> ViewsOfEmployeeAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.SensitiveViews.AsNoTracking().Where(view => view.EmployeeId == employeeId).OrderBy(view => view.ViewedAt).ThenBy(view => view.Id).ToListAsync());

    public static Task<int> CountViewsAsync(this ApiFactory factory) => factory.QueryAsync(db => db.SensitiveViews.CountAsync());

    public static async Task<Guid> UserIdOfAsync(this HttpClient client) =>
        Guid.Parse((await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("userId").GetString()!);
}
