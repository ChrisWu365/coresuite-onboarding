import { useQuery } from '@tanstack/react-query'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { useCan, useSiteLimited } from '@/components/layout/use-can'
import { NativeSelect } from '@/components/ui/native-select'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'

/** "" = All sites, a site id, or `notAssignedSite`. The select is fed by the active sites (the Sites page's default list). */
export function EmployeeSiteFilter({ value, onChange }: Readonly<{ value: string; onChange: (siteId: string) => void }>) {
  // Without `sites.read` the list is not requested: the select offers only All sites and Not assigned.
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: useCan('sites.read') })
  const limited = useSiteLimited()
  return (
    <NativeSelect aria-label="Filter by site" className="h-9 w-auto" value={value} onChange={(event) => onChange(event.target.value)}>
      <option value="">All sites</option>
      {sites.data?.map((site) => (
        <option key={site.id} value={site.id}>
          {site.name}
        </option>
      ))}
      {/* AC-55.12: a limited member sees nobody without a site. */}
      {!limited && <option value={notAssignedSite}>Not assigned</option>}
    </NativeSelect>
  )
}
