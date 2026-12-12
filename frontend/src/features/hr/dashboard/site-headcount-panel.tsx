import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { DashboardPanel } from './dashboard-panel'
import { getSiteHeadcount, siteHeadcountKey } from './dashboard-api'

export function SiteHeadcountPanel() {
  const query = useQuery({ queryKey: siteHeadcountKey, queryFn: getSiteHeadcount })
  return (
    <DashboardPanel
      title="Site headcount"
      query={query}
      isEmpty={(sites) => sites.length === 0}
      emptyMessage="No active sites."
    >
      {(sites) => (
        <ul className="flex flex-col gap-1 text-sm">
          {sites.map((site) => (
            <li key={site.siteId} className="flex justify-between">
              <Link to="/sites/$siteId" params={{ siteId: site.siteId }} className="font-medium text-foreground hover:text-accent">
                {site.siteName}
              </Link>
              <span className="font-medium text-foreground">{Number(site.headcount)}</span>
            </li>
          ))}
        </ul>
      )}
    </DashboardPanel>
  )
}
