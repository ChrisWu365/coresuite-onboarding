import { createFileRoute } from '@tanstack/react-router'
import { Building2 } from 'lucide-react'
import { Button } from '@/components/ui/button'

export const Route = createFileRoute('/')({
  component: HomePage,
})

function HomePage() {
  return (
    <section className="flex flex-col items-start gap-6 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs">
      <div className="flex items-center gap-2">
        <Building2 className="size-5 text-indigo-600" />
        <h1 className="text-lg font-semibold">CoreSuite HRMS</h1>
      </div>
      <p className="text-sm text-slate-600">
        Scaffolding is in place. Sign-in and site management arrive in the next cycles.
      </p>
      <Button disabled>Coming soon</Button>
    </section>
  )
}
