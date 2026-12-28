import { createFileRoute, redirect } from '@tanstack/react-router'
import { PageNotFound } from '@/components/layout/page-not-found'

// The pages that lived at the top level before they moved under /app; bookmarks and old emails still name them.
const oldAdminAreas = new Set(['candidates', 'employees', 'sites', 'contracts', 'hs-documents', 'email-templates', 'email-outbox', 'members'])

export const Route = createFileRoute('/$')({
  beforeLoad: ({ location }) => {
    const first = location.pathname.split('/')[1]?.toLowerCase() ?? ''
    if (oldAdminAreas.has(first)) throw redirect({ href: `/app${location.href}`, replace: true })
  },
  component: PageNotFound,
})
