import { createFileRoute } from '@tanstack/react-router'
import { RolesPage } from '@/features/hr/roles/roles-page'

export const Route = createFileRoute('/app/roles')({
  staticData: { access: 'roles.manage' },
  component: RolesPage,
})
