import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { CandidateApiError } from '@/api/candidate-api-error'
import { DetailColumns } from '@/components/layout/detail-columns'
import { PageHeader } from '@/components/layout/page-header'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { CandidateAgreementCard } from './candidate-agreement-card'
import { CandidateAlerts } from './candidate-alerts'
import { CandidateDetailsCard } from './candidate-details-card'
import { CandidateDocuments } from './candidate-documents'
import { CandidateHeader } from './candidate-header'
import { CandidateHistory } from './candidate-history'
import { CandidateInductionCard } from './candidate-induction-card'
import { CandidateOnboarding } from './candidate-onboarding'
import { CandidateSignatureCard } from './candidate-signature-card'
import { candidateDetailKey, getCandidate } from './candidates-api'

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
          <CandidateAlerts candidate={data} />
          <DetailColumns
            main={
              <>
                <CandidateOnboarding candidate={data} />
                <CandidateSignatureCard candidate={data} />
                <CandidateInductionCard candidate={data} />
                <CandidateDocuments candidate={data} />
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
