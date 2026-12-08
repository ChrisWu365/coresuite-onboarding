import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft } from 'lucide-react'
import { CandidateApiError } from '@/api/candidate-api-error'
import { LoadError } from '@/features/hr/shared/load-error'
import { CandidateActions } from './candidate-actions'
import { CandidateAgreementCard } from './candidate-agreement-card'
import { CandidateInductionCard } from './candidate-induction-card'
import { CandidateSignatureCard } from './candidate-signature-card'
import { CandidateDetailsCard } from './candidate-details-card'
import { CandidateDocuments } from './candidate-documents'
import { CandidateOnboarding } from './candidate-onboarding'
import { CandidateHistory } from './candidate-history'
import { candidateDetailKey, getCandidate } from './candidates-api'

const messageClass = 'p-12 text-center text-sm text-slate-600'

export function CandidateDetailPage({ candidateId }: Readonly<{ candidateId: string }>) {
  const candidate = useQuery({
    queryKey: candidateDetailKey(candidateId),
    queryFn: () => getCandidate(candidateId),
  })

  const notFound = candidate.error instanceof CandidateApiError && candidate.error.status === 404

  return (
    <div className="flex flex-col gap-6">
      <Link to="/candidates" className="inline-flex items-center gap-1 text-sm text-indigo-600">
        <ArrowLeft className="size-4" />
        Back to candidates
      </Link>
      {candidate.isPending && <p className={messageClass}>Loading…</p>}
      {candidate.isError && !candidate.data && (
        <LoadError
          message={notFound ? 'Candidate not found.' : 'Could not load the candidate. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void candidate.refetch()}
        />
      )}
      {candidate.data && (
        <>
          <CandidateDetailsCard candidate={candidate.data} />
          <CandidateAgreementCard candidate={candidate.data} />
          <CandidateSignatureCard candidate={candidate.data} />
          <CandidateInductionCard candidate={candidate.data} />
          <CandidateOnboarding candidate={candidate.data} />
          <CandidateActions candidate={candidate.data} />
          <CandidateDocuments candidate={candidate.data} />
          <CandidateHistory history={candidate.data.history} />
        </>
      )}
    </div>
  )
}
