import { createFileRoute } from '@tanstack/react-router'
import { CompanyPage } from '@/features/hr/platform/company-page'

// `created` is set once, by the New company sheet, so the page can say the company was created.
type CompanySearch = { created?: true }

export const Route = createFileRoute('/platform/$tenantId')({
  validateSearch: (search: Record<string, unknown>): CompanySearch => ({ created: search.created === true || search.created === 'true' ? true : undefined }),
  component: RouteComponent,
})

function RouteComponent() {
  const { tenantId } = Route.useParams()
  const { created } = Route.useSearch()
  return <CompanyPage tenantId={tenantId} created={created === true} />
}
