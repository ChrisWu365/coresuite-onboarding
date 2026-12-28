import { createFileRoute } from '@tanstack/react-router'
import { MembersPage } from '@/features/hr/members/members-page'

export const Route = createFileRoute('/app/members')({
  staticData: { access: 'members.read' },
  component: MembersPage,
})
