import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft, Pencil } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import type { Site } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/features/hr/shared/load-error'
import { SiteDetailError, getSite, siteDetailKey } from './site-detail-api'
import { SiteFormSheet } from './site-form-sheet'

const messageClass = 'p-12 text-center text-sm text-slate-600'
const badgeBase = 'rounded-full border px-2.5 py-0.5 text-xs font-medium'

type Props = Readonly<{
  siteId: string
  /** The assignments section: composed by the route, because it belongs to another feature. */
  assignments: (site: Site) => ReactNode
}>

export function SiteDetailPage({ siteId, assignments }: Props) {
  const [editing, setEditing] = useState(false)
  const site = useQuery({
    queryKey: siteDetailKey(siteId),
    queryFn: () => getSite(siteId),
    // A missing site will not appear on retry.
    retry: (count, error) => !(error instanceof SiteDetailError && error.status === 404) && count < 1,
  })
  const notFound = site.error instanceof SiteDetailError && site.error.status === 404

  return (
    <div className="flex flex-col gap-6">
      <Link to="/sites" className="inline-flex items-center gap-1 text-sm text-indigo-600">
        <ArrowLeft className="size-4" />
        Back to sites
      </Link>
      {site.isPending && <p className={messageClass}>Loading…</p>}
      {site.isError && !site.data && (
        <LoadError
          message={notFound ? 'Site not found' : 'Could not load the site. Reload the page to try again.'}
          onRetry={notFound ? undefined : () => void site.refetch()}
        />
      )}
      {site.data && (
        <>
          <section className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
            <div className="flex flex-wrap items-center gap-3">
              <h1 className="text-lg font-semibold">{site.data.name}</h1>
              <span
                className={`${badgeBase} ${site.data.isActive ? 'border-emerald-200 bg-emerald-50 text-emerald-700' : 'border-rose-200 bg-rose-50 text-rose-700'}`}
              >
                {site.data.isActive ? 'Active' : 'Inactive'}
              </span>
              <Button variant="outline" size="sm" className="ml-auto" onClick={() => setEditing(true)}>
                <Pencil className="size-4" />
                Edit site
              </Button>
            </div>
            <dl className="grid gap-4 sm:grid-cols-2">
              <div className="flex flex-col gap-0.5">
                <dt className="text-xs font-medium text-slate-500">Address</dt>
                <dd className="text-sm break-words">{site.data.address || <span className="text-slate-400">Not provided</span>}</dd>
              </div>
              <div className="flex flex-col gap-0.5">
                <dt className="text-xs font-medium text-slate-500">Updated</dt>
                <dd className="text-sm">{formatDateTime(site.data.updatedAt)}</dd>
              </div>
            </dl>
          </section>
          {assignments(site.data)}
          <SiteFormSheet open={editing} site={site.data} onClose={() => setEditing(false)} />
        </>
      )}
    </div>
  )
}
