import { createFileRoute } from '@tanstack/react-router'
import { CandidateDetailPage } from '@/features/hr/candidates/candidate-detail-page'

export const Route = createFileRoute('/candidates/$candidateId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { candidateId } = Route.useParams()
  return <CandidateDetailPage candidateId={candidateId} />
}
