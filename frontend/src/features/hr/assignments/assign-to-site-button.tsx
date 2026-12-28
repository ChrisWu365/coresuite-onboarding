import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { AssignSiteDialog } from './assign-site-dialog'

type Props = Readonly<{ employeeId: string; offer?: boolean }>

/**
 * AC-48.10: the button and its dialog. Both permissions, because the dialog changes the employee and lists the sites. Only the
 * button goes when a permission or `offer` does: an open dialog keeps its input and the message of a refused action (AC-31.21).
 */
export function AssignToSiteButton({ employeeId, offer = true }: Props) {
  const [assigning, setAssigning] = useState(false)
  const canManage = useCan('employees.manage')
  const canListSites = useCan('sites.read')
  // Same query as the Sites page's default list: active sites only. Fetched only while the dialog is open.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: assigning })

  return (
    <>
      {offer && canManage && canListSites && (
        <Button variant="secondary" size="sm" onClick={() => setAssigning(true)}>
          <Plus className="size-4" />
          Assign to a site
        </Button>
      )}
      {assigning && (
        <AssignSiteDialog
          employeeId={employeeId}
          choices={{
            options: (sites.data ?? []).map((site) => ({ value: site.id, label: site.name })),
            isPending: sites.isPending,
            isError: sites.isError,
            onRetry: () => void sites.refetch(),
          }}
          onClose={() => setAssigning(false)}
        />
      )}
    </>
  )
}
