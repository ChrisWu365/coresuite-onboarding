import { createFileRoute } from '@tanstack/react-router'
import { EmailTemplatesPage } from '@/features/hr/email-templates/email-templates-page'

export const Route = createFileRoute('/email-templates/')({
  component: EmailTemplatesPage,
})
