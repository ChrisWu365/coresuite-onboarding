import { createFileRoute } from '@tanstack/react-router'
import { HsDocumentDetailPage } from '@/features/hr/hs-documents/hs-document-detail-page'

export const Route = createFileRoute('/hs-documents/$hsDocumentId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { hsDocumentId } = Route.useParams()
  return <HsDocumentDetailPage hsDocumentId={hsDocumentId} />
}
