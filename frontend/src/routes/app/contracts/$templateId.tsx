import { createFileRoute } from '@tanstack/react-router'
import { ContractTemplateDetailPage } from '@/features/hr/contract-templates/contract-template-detail-page'

export const Route = createFileRoute('/app/contracts/$templateId')({
  staticData: { access: 'contract_templates.read' },
  component: RouteComponent,
})

function RouteComponent() {
  const { templateId } = Route.useParams()
  return <ContractTemplateDetailPage templateId={templateId} />
}
