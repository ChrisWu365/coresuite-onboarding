using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The personal fields of an employee are ciphertext in the database, bound to their row and column.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeEncryptionTests(ApiFactory factory)
{
    private static readonly string[] EncryptedColumns =
        ["email", "date_of_birth", "phone", "address", "emergency_contact_name", "emergency_contact_phone", "emergency_contact_relationship"];

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Every_personal_column_holds_ciphertext_not_the_plain_value()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var request = ValidUpdate();
        using var response = await PutAsync(admin, employee.Id, request);
        Assert.True(response.IsSuccessStatusCode);
        var plain = new Dictionary<string, string>
        {
            ["email"] = (string)request["email"]!,
            ["date_of_birth"] = "1988-03-04",
            ["phone"] = "09 123 4567",
            ["address"] = "2 King Street, Wellington",
            ["emergency_contact_name"] = "Sam Smith",
            ["emergency_contact_phone"] = "022 123 4567",
            ["emergency_contact_relationship"] = "Sibling",
        };

        foreach (var column in EncryptedColumns)
        {
            var raw = await factory.RawColumnAsync(employee.Id, column);

            Assert.NotNull(raw);
            Assert.DoesNotContain(plain[column], raw);
            Assert.NotEqual(plain[column], raw);
        }
    }

    [Fact]
    public async Task The_start_date_is_stored_as_a_plain_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        using var response = await PutAsync(admin, employee.Id, ValidUpdate());
        Assert.True(response.IsSuccessStatusCode);

        var stored = await factory.QueryAsync(db => db.Database
            .SqlQuery<DateOnly>($"SELECT start_date AS \"Value\" FROM hr.employees WHERE id = {employee.Id}").SingleAsync());

        Assert.Equal(new DateOnly(2027, 2, 1), stored);
    }

    [Fact]
    public async Task A_phone_ciphertext_moved_to_another_employee_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var victim = await factory.NewEmployeeAsync(admin);
        var other = await factory.NewEmployeeAsync(admin);
        var original = await factory.RawColumnAsync(victim.Id, "phone");
        var foreign = await factory.RawColumnAsync(other.Id, "phone");

        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET phone = {foreign} WHERE id = {victim.Id}"));
        try
        {
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.EmployeeAsync(victim.Id));
            using var response = await admin.GetAsync($"{EmployeesUrl}/{victim.Id}");
            Assert.Equal(System.Net.HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            // The database is shared: put the row back so the list endpoint keeps working for the other tests.
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET phone = {original} WHERE id = {victim.Id}"));
        }

        Assert.Equal(CandidatesApiTests.Submission.Phone, (await GetDetailAsync(admin, victim.Id)).Phone);
    }

    [Fact]
    public async Task A_phone_ciphertext_moved_to_another_column_of_the_same_row_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var phone = await factory.RawColumnAsync(employee.Id, "phone");
        var original = await factory.RawColumnAsync(employee.Id, "address");

        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET address = {phone} WHERE id = {employee.Id}"));
        try
        {
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.EmployeeAsync(employee.Id));
        }
        finally
        {
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET address = {original} WHERE id = {employee.Id}"));
        }
    }
}
