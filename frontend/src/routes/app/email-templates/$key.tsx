import { createFileRoute } from '@tanstack/react-router'
import { EmailTemplateEditPage } from '@/features/hr/email-templates/email-template-edit-page'

export const Route = createFileRoute('/app/email-templates/$key')({
  staticData: { access: 'emails.read' },
  component: RouteComponent,
})

function RouteComponent() {
  const { key } = Route.useParams()
  return <EmailTemplateEditPage templateKey={key} />
}
