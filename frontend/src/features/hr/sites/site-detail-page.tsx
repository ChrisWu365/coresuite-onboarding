import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Pencil } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import type { Site } from '@/api/sites-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/components/ui/load-error'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { SiteDetailError, getSite, siteDetailKey } from './site-detail-api'
import { SiteFormSheet } from './site-form-sheet'
import { useSiteDeactivation, type CurrentAssignments } from './use-site-deactivation'
import { Loading } from '@/components/ui/loading'

const listCrumb = (
  <Link key="list" to="/app/sites" className="text-accent hover:underline">
    Sites
  </Link>
)

type Props = Readonly<{
  siteId: string
  /** The "People assigned" value: composed by the route, because the assignments belong to another feature. Absent when the member cannot read employees. */
  peopleAssigned?: ReactNode
  /** The assignments section: composed by the route, because it belongs to another feature. Renders nothing when the member cannot read employees. */
  assignments: (site: Site) => ReactNode
  /** What the deactivation dialog states: composed by the route too. Absent when the member cannot read employees. */
  currentAssignments?: CurrentAssignments
}>

export function SiteDetailPage({ siteId, peopleAssigned, assignments, currentAssignments }: Props) {
  const [editing, setEditing] = useState(false)
  const canManage = useCan('sites.manage')
  const site = useQuery({
    queryKey: siteDetailKey(siteId),
    queryFn: () => getSite(siteId),
  })
  const notFound = site.error instanceof SiteDetailError && site.error.status === 404
  // AC-55.18: a site that is not the member's any more does not stay on screen from the last read.
  const data = notFound ? undefined : site.data
  const activation = useSiteDeactivation(data, currentAssignments)

  return (
    <div className="flex flex-col gap-6">
      {!data && <PageHeader title="Site" breadcrumb={[listCrumb]} />}
      {site.isPending && <Loading />}
      {site.isError && !data && (
        <LoadError
          message={notFound ? 'Site not found' : 'Could not load the site. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void site.refetch()}
        />
      )}
      {data && (
        <>
          <PageHeader
            title={data.name}
            breadcrumb={[listCrumb, <span key="current">{data.name}</span>]}
            meta={<StatusBadge kind="activation" status={data.isActive ? 'Active' : 'Inactive'} />}
            actions={
              canManage && (
                <>
                  {activation.button}
                  <Button variant="secondary" onClick={() => setEditing(true)}>
                    <Pencil className="size-4" />
                    Edit site
                  </Button>
                </>
              )
            }
          />
          {activation.extras}
          <Card>
            <CardHeader title="Details" />
            <CardContent>
              <dl className="grid gap-4 sm:grid-cols-3">
                <Field label="Address">{data.address || undefined}</Field>
                {peopleAssigned && <Field label="People assigned">{peopleAssigned}</Field>}
                <Field label="Updated">{formatDateTime(data.updatedAt)}</Field>
              </dl>
            </CardContent>
          </Card>
          {assignments(data)}
          <SiteFormSheet open={editing} site={data} onClose={() => setEditing(false)} />
        </>
      )}
    </div>
  )
}
