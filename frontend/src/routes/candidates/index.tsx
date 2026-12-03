import { createFileRoute } from '@tanstack/react-router'
import { CandidatesPage } from '@/features/hr/candidates/candidates-page'

export const Route = createFileRoute('/candidates/')({
  component: CandidatesPage,
})
