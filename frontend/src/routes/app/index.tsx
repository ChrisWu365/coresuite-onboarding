import { createFileRoute } from '@tanstack/react-router'
import { DashboardPage } from '@/features/hr/dashboard/dashboard-page'

export const Route = createFileRoute('/app/')({
  staticData: { access: 'every-member' },
  component: DashboardPage,
})
