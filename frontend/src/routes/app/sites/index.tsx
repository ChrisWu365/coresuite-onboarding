import { createFileRoute } from '@tanstack/react-router'
import { SitesPage } from '@/features/hr/sites/sites-page'

export const Route = createFileRoute('/app/sites/')({
  staticData: { access: 'sites.read' },
  component: SitesPage,
})
