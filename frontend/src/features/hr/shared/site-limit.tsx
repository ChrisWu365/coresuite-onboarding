import { useQuery } from '@tanstack/react-query'
import { MapPin } from 'lucide-react'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { useCan } from '@/components/layout/use-can'
import { Alert } from '@/components/ui/alert'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'

/** AC-55.24: the dashboard and the employee list of a limited member say whose people they show. */
export function SiteLimitNotice() {
  // The server answers a limited member with their own sites only. Without `sites.read` the names are left out.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: useCan('sites.read') })
  return (
    <Alert tone="info" title="You see the people at your sites" aria-label="You see the people at your sites">
      {sites.data?.map((site) => site.name).join(', ')}
    </Alert>
  )
}

const whom = 'Ask the person who manages CoreSuite at your company.'

export function NoSitesYet() {
  return <EmptyState icon={MapPin} title="No sites yet" description={`You see people once an owner or admin gives you a site. ${whom}`} />
}

export function NobodyAtSites() {
  return <EmptyState icon={MapPin} title="Nobody at your sites" description={`People appear here once HR assigns them to one of your sites. ${whom}`} />
}

/** A limited member without any site: nothing else to show on the page. */
export function NoSitesCard() {
  return (
    <Card>
      <NoSitesYet />
    </Card>
  )
}
