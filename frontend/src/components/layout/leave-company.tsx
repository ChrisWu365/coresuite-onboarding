import { DoorOpen } from 'lucide-react'
import { lazy, Suspense, useState } from 'react'
import { Button } from '@/components/ui/button'
import { RailTip } from './rail-tip'
import { useTenants } from './tenant-context'

// The dialog (Radix) is a chunk of its own, loaded on the first click.
const LeaveCompanyDialog = lazy(() => import('./leave-company-dialog'))

/** AC-33.19: "Leave company" in the sidebar user panel, for every member including a plain Member. The icon only in the rail. */
export function LeaveCompany({ collapsed }: Readonly<{ collapsed: boolean }>) {
  const company = useTenants()?.active.name
  const [open, setOpen] = useState(false)
  if (!company) return null
  return (
    <>
      {collapsed ? (
        <Button variant="ghost" size="icon" aria-label="Leave company" className="group relative" onClick={() => setOpen(true)}>
          <DoorOpen />
          <RailTip label="Leave company" />
        </Button>
      ) : (
        <Button variant="ghost" className="w-full justify-start" onClick={() => setOpen(true)}>
          <DoorOpen />
          Leave company
        </Button>
      )}
      {open && (
        <Suspense fallback={null}>
          <LeaveCompanyDialog company={company} onClose={() => setOpen(false)} />
        </Suspense>
      )}
    </>
  )
}
