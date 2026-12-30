using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates.Activate;

public sealed class ActivateCandidateHandler(CandidateActivation activation)
{
    /// <summary>
    /// Activates one candidate (<see cref="CandidateActivation"/>) and answers with the employee, also for a candidate that
    /// already has one.
    /// </summary>
    public async Task<Result<EmployeeResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var result = await activation.ActivateAsync(id, new ActivationAttempt(), ct);
        return result.IsSuccess
            ? Result.Success(EmployeeResponse.From(result.Value.Employee))
            : Result.Failure<EmployeeResponse>(result.Error);
    }
}
