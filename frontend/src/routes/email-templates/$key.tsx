import { createFileRoute } from '@tanstack/react-router'
import { EmailTemplateEditPage } from '@/features/hr/email-templates/email-template-edit-page'

export const Route = createFileRoute('/email-templates/$key')({
  component: RouteComponent,
})

function RouteComponent() {
  const { key } = Route.useParams()
  return <EmailTemplateEditPage templateKey={key} />
}
