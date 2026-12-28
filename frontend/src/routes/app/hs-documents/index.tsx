import { createFileRoute } from '@tanstack/react-router'
import { HsDocumentsPage } from '@/features/hr/hs-documents/hs-documents-page'

export const Route = createFileRoute('/app/hs-documents/')({
  staticData: { access: 'hs.read' },
  component: HsDocumentsPage,
})
