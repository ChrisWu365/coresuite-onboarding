import { Link } from '@tanstack/react-router'
import { Building2 } from 'lucide-react'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import type { DashboardOverview } from './dashboard-api'
import { namesText } from './dashboard-format'

const rowClass = 'grid grid-cols-[minmax(0,120px)_minmax(0,1fr)_28px] items-center gap-3'
const shownUnassigned = 3

/** People per active site (a bar scaled to the largest), then the active employees without a site, by name. */
export function SiteAllocation({ title, sites, unassigned }: Readonly<Pick<DashboardOverview, 'sites' | 'unassigned'> & { title: string }>) {
  const largest = Math.max(1, ...sites.map((site) => Number(site.headcount)))
  return (
    <Card aria-label={title}>
      <CardHeader title={title} actions={<Link to="/app/sites" className="text-sm font-medium text-accent hover:underline">Sites</Link>} />
      {sites.length === 0 && unassigned.length === 0 ? (
        <EmptyState icon={Building2} title="No active sites" description="Sites appear here once you add one." />
      ) : (
        <CardContent>
          <ul className="flex flex-col gap-3 text-sm">
            {sites.map((site) => (
              <li key={site.siteId} className={rowClass}>
                <Link to="/app/sites/$siteId" params={{ siteId: site.siteId }} className="truncate font-medium text-foreground hover:text-accent">
                  {site.siteName}
                </Link>
                <span aria-hidden="true" className="h-2 overflow-hidden rounded bg-neutral-soft">
                  <span className="block h-full rounded bg-accent" style={{ width: `${Math.round((Number(site.headcount) / largest) * 100)}%` }} />
                </span>
                <span data-slot="site-count" className="text-right font-semibold tabular-nums">{Number(site.headcount)}</span>
              </li>
            ))}
            {unassigned.length > 0 && (
              <li className={`${rowClass} border-t border-border pt-3`}>
                <span className="font-medium text-warning">Not assigned</span>
                <span className="text-[13px] text-muted-foreground">
                  {namesText(unassigned.slice(0, shownUnassigned).map((person) => person.fullName), unassigned.length)}
                </span>
                <span className="text-right font-semibold text-warning tabular-nums">{unassigned.length}</span>
              </li>
            )}
          </ul>
        </CardContent>
      )}
    </Card>
  )
}
