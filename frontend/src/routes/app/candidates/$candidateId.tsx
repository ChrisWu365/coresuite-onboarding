import { createFileRoute } from '@tanstack/react-router'
import { CandidateDetailPage } from '@/features/hr/candidates/candidate-detail-page'

export const Route = createFileRoute('/app/candidates/$candidateId')({
  staticData: { access: 'candidates.read' },
  component: RouteComponent,
})

function RouteComponent() {
  const { candidateId } = Route.useParams()
  // A new page per candidate: "Next candidate to activate" must not carry over what was revealed for the last one.
  return <CandidateDetailPage key={candidateId} candidateId={candidateId} />
}
