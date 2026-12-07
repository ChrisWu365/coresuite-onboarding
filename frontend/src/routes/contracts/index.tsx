import { createFileRoute } from '@tanstack/react-router'
import { ContractTemplatesPage } from '@/features/hr/contract-templates/contract-templates-page'

export const Route = createFileRoute('/contracts/')({
  component: ContractTemplatesPage,
})
