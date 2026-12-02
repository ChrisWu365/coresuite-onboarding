import { createFileRoute } from '@tanstack/react-router'
import { Building2 } from 'lucide-react'

export const Route = createFileRoute('/sites')({
  component: SitesPage,
})

// Placeholder until cycle 4 delivers the Sites table and form.
function SitesPage() {
  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-lg font-semibold">Sites</h1>
      <section className="flex flex-col items-center gap-3 rounded-lg border border-slate-200/80 bg-white p-12 text-center shadow-xs">
        <Building2 className="size-5 text-slate-400" />
        <p className="text-sm font-medium">Site management is coming soon</p>
        <p className="max-w-sm text-sm text-slate-600">
          You are signed in. Creating and managing sites will be available here in an upcoming release.
        </p>
      </section>
    </div>
  )
}
