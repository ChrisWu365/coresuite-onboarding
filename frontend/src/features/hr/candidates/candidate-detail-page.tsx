import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { CandidateApiError } from '@/api/candidate-api-error'
import { PageHeader } from '@/components/layout/page-header'
import { Badge } from '@/components/ui/badge'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { CandidateActions } from './candidate-actions'
import { CandidateAgreementCard } from './candidate-agreement-card'
import { CandidateInductionCard } from './candidate-induction-card'
import { CandidateSignatureCard } from './candidate-signature-card'
import { CandidateDetailsCard } from './candidate-details-card'
import { CandidateDocuments } from './candidate-documents'
import { CandidateOnboarding } from './candidate-onboarding'
import { CandidateHistory } from './candidate-history'
import { candidateDetailKey, getCandidate } from './candidates-api'
import { Loading } from '@/components/ui/loading'

const listCrumb = (
  <Link key="list" to="/candidates" className="text-accent hover:underline">
    Candidates
  </Link>
)

export function CandidateDetailPage({ candidateId }: Readonly<{ candidateId: string }>) {
  const candidate = useQuery({
    queryKey: candidateDetailKey(candidateId),
    queryFn: () => getCandidate(candidateId),
  })

  const notFound = candidate.error instanceof CandidateApiError && candidate.error.status === 404
  const data = candidate.data

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={data?.fullName ?? 'Candidate'}
        breadcrumb={data ? [listCrumb, <span key="current">{data.fullName}</span>] : [listCrumb]}
        meta={
          data && (
            <>
              <StatusBadge kind="candidate" status={data.status} />
              {data.convertedEmployeeId && <Badge tone="success">Activated</Badge>}
            </>
          )
        }
      />
      {candidate.isPending && <Loading />}
      {candidate.isError && !data && (
        <LoadError
          message={notFound ? 'Candidate not found.' : 'Could not load the candidate. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void candidate.refetch()}
        />
      )}
      {data && (
        <>
          <CandidateDetailsCard candidate={data} />
          <CandidateAgreementCard candidate={data} />
          <CandidateSignatureCard candidate={data} />
          <CandidateInductionCard candidate={data} />
          <CandidateOnboarding candidate={data} />
          <CandidateActions candidate={data} />
          <CandidateDocuments candidate={data} />
          <CandidateHistory history={data.history} />
        </>
      )}
    </div>
  )
}
