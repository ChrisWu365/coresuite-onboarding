using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Conversion gives the employee its own copy of the candidate's six personal fields, encrypted for the employee row.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeConversionProfileTests(ApiFactory factory)
{
    [Fact]
    public async Task Conversion_copies_the_six_fields_and_the_candidate_keeps_its_own()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Approved);

        var employee = await ConvertAsync(admin, candidateId);

        var stored = await factory.EmployeeAsync(employee.Id);
        Assert.Equal(Submission.DateOfBirth, stored.DateOfBirth);
        Assert.Equal(Submission.Phone, stored.Phone);
        Assert.Equal(Submission.Address, stored.Address);
        Assert.Equal(Submission.EmergencyContactName, stored.EmergencyContactName);
        Assert.Equal(Submission.EmergencyContactPhone, stored.EmergencyContactPhone);
        Assert.Equal(Submission.EmergencyContactRelationship, stored.EmergencyContactRelationship);
        Assert.Null(stored.StartDate);

        // The employee's ciphertext is its own: different from the candidate's, because it is bound to another row.
        var candidateRaw = await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT phone AS "Value" FROM hr.candidates WHERE id = {candidateId}""").SingleAsync());
        Assert.NotEqual(candidateRaw, await factory.RawColumnAsync(employee.Id, "phone"));
        Assert.Equal(Submission.Phone, (await factory.CandidateAsync(candidateId)).Phone);
    }
}
