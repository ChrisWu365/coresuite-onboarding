import { createFileRoute } from '@tanstack/react-router'
import { CandidateDetailPage } from '@/features/hr/candidates/candidate-detail-page'

export const Route = createFileRoute('/app/candidates/$candidateId')({
  staticData: { access: 'candidates.read' },
  component: RouteComponent,
})

function RouteComponent() {
  const { candidateId } = Route.useParams()
  return <CandidateDetailPage candidateId={candidateId} />
}
