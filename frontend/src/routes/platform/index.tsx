import { createFileRoute } from '@tanstack/react-router'
import { CompaniesPage } from '@/features/hr/platform/companies-page'

export const Route = createFileRoute('/platform/')({
  component: CompaniesPage,
})
