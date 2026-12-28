import { createFileRoute } from '@tanstack/react-router'
import { HsDocumentDetailPage } from '@/features/hr/hs-documents/hs-document-detail-page'

export const Route = createFileRoute('/app/hs-documents/$hsDocumentId')({
  staticData: { access: 'hs.read' },
  component: RouteComponent,
})

function RouteComponent() {
  const { hsDocumentId } = Route.useParams()
  return <HsDocumentDetailPage hsDocumentId={hsDocumentId} />
}
