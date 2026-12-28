import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { CandidateApiError } from '@/api/candidate-api-error'
import { DetailColumns } from '@/components/layout/detail-columns'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { SensitiveViewsLog } from '@/features/hr/shared/sensitive-views-log'
import { useActivationMessage } from '@/features/hr/shared/use-activation-message'
import { useShown } from '@/features/hr/shared/use-shown'
import { ActivationMessage } from './activation-message'
import { ActivateBlockedAlert, ApproveBlockedAlert } from './blocked-action-alerts'
import { CandidateAgreementCard } from './candidate-agreement-card'
import { CandidateAlerts } from './candidate-alerts'
import { CandidateDetailsCard } from './candidate-details-card'
import { CandidateDocuments } from './candidate-documents'
import { CandidateHeader } from './candidate-header'
import { CandidateHistory } from './candidate-history'
import { CandidateInductionCard } from './candidate-induction-card'
import { CandidateOnboarding } from './candidate-onboarding'
import { CandidateSignatureCard } from './candidate-signature-card'
import { showCandidateHealth } from './candidate-show-api'
import { candidateDetailKey, getCandidate } from './candidates-api'

const listCrumb = (
  <Link key="list" to="/app/candidates" className="text-accent hover:underline">
    Candidates
  </Link>
)

export function CandidateDetailPage({ candidateId }: Readonly<{ candidateId: string }>) {
  const candidate = useQuery({
    queryKey: candidateDetailKey(candidateId),
    queryFn: () => getCandidate(candidateId),
  })

  // AC-41.2: one Show state for the health group and the alert that names its topics.
  const health = useShown(() => showCandidateHealth(candidateId))
  const notFound = candidate.error instanceof CandidateApiError && candidate.error.status === 404
  const data = candidate.data
  const activation = useActivationMessage()
  // AC-48.9: a member who cannot open the employee reads the message here.
  const canOpenEmployee = useCan('employees.read')

  return (
    <div className="flex flex-col gap-5">
      {!data && <PageHeader title="Candidate" breadcrumb={[listCrumb]} />}
      {candidate.isPending && <Loading />}
      {candidate.isError && !data && (
        <LoadError
          message={notFound ? 'Candidate not found.' : 'Could not load the candidate. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void candidate.refetch()}
        />
      )}
      {data && (
        <>
          <CandidateHeader candidate={data} breadcrumb={[listCrumb]} />
          {activation.shown && !canOpenEmployee && data.convertedEmployeeId && <ActivationMessage name={data.fullName} onDismiss={activation.dismiss} />}
          <ApproveBlockedAlert candidate={data} />
          <ActivateBlockedAlert candidate={data} />
          <CandidateAlerts candidate={data} health={health} />
          <DetailColumns
            main={
              <>
                <CandidateOnboarding candidate={data} health={health} />
                <CandidateSignatureCard candidate={data} />
                <CandidateInductionCard candidate={data} />
                <CandidateDocuments candidate={data} />
                <SensitiveViewsLog subject="candidates" id={data.id} />
              </>
            }
            side={
              <>
                <CandidateDetailsCard candidate={data} />
                <CandidateAgreementCard candidate={data} />
                <CandidateHistory history={data.history} />
              </>
            }
          />
        </>
      )}
    </div>
  )
}
