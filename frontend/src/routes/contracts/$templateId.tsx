import { createFileRoute } from '@tanstack/react-router'
import { ContractTemplateDetailPage } from '@/features/hr/contract-templates/contract-template-detail-page'

export const Route = createFileRoute('/contracts/$templateId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { templateId } = Route.useParams()
  return <ContractTemplateDetailPage templateId={templateId} />
}
