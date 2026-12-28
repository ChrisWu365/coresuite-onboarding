import { createFileRoute } from '@tanstack/react-router'
import { ContractTemplatesPage } from '@/features/hr/contract-templates/contract-templates-page'

export const Route = createFileRoute('/app/contracts/')({
  staticData: { access: 'contract_templates.read' },
  component: ContractTemplatesPage,
})
