using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The status machine of a candidate: the only place a status changes.</summary>
public sealed partial class Candidate
{
    private StateMachine<CandidateStatus, CandidateTrigger>? _machine;

    private StateMachine<CandidateStatus, CandidateTrigger> Machine => _machine ??= BuildMachine();

    private void EnsureCanFire(CandidateTrigger trigger)
    {
        if (!Machine.CanFire(trigger))
        {
            throw InvalidTransition(Status, trigger);
        }
    }

    private StateMachine<CandidateStatus, CandidateTrigger> BuildMachine()
    {
        var machine = new StateMachine<CandidateStatus, CandidateTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, trigger) => throw InvalidTransition(status, trigger));

        machine.Configure(CandidateStatus.Draft)
            .Permit(CandidateTrigger.Invite, CandidateStatus.Invited);
        // The candidate edits only while Invited; the link may be replaced while the candidate can still use it.
        machine.Configure(CandidateStatus.Invited)
            .Permit(CandidateTrigger.Submit, CandidateStatus.DetailsSubmitted)
            .InternalTransition(CandidateTrigger.RegenerateLink, () => { })
            .InternalTransition(CandidateTrigger.ResendLink, () => { });
        // A transient state inside the submit request: either the agreement follows at once or HR reviews first.
        machine.Configure(CandidateStatus.DetailsSubmitted)
            .Permit(CandidateTrigger.AwaitReview, CandidateStatus.PendingReview)
            .Permit(CandidateTrigger.GenerateAgreement, CandidateStatus.ContractReady);
        machine.Configure(CandidateStatus.PendingReview)
            .Permit(CandidateTrigger.GenerateAgreement, CandidateStatus.ContractReady)
            .Permit(CandidateTrigger.RequestChanges, CandidateStatus.Invited)
            .Permit(CandidateTrigger.Reject, CandidateStatus.Rejected);
        // Slice 13 stand-in for the activation (slice 17): HR converts a candidate whose agreement is out, or a migrated
        // one that is ready for activation, and the candidate is done.
        machine.Configure(CandidateStatus.ContractReady)
            .Permit(CandidateTrigger.Convert, CandidateStatus.Active)
            .InternalTransition(CandidateTrigger.RegenerateLink, () => { })
            .InternalTransition(CandidateTrigger.ResendLink, () => { });
        machine.Configure(CandidateStatus.ReadyForActivation)
            .Permit(CandidateTrigger.Convert, CandidateStatus.Active);
        // ContractSigned and ReadyForActivation have no other way in yet (slices 14 and 16); Active and Rejected are final.

        return machine;
    }

    private static DomainException InvalidTransition(CandidateStatus status, CandidateTrigger trigger) =>
        new($"'{trigger}' is not allowed while the candidate is {status}.");
}
