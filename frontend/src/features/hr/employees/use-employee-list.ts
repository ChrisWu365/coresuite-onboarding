import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { employeeListKey, listEmployees, type EmployeeListQuery, type EmployeeSort, type LifecycleStatus } from '@/api/employees-list-api'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { useTenants } from '@/components/layout/tenant-context'
import { useCan, useSiteLimited } from '@/components/layout/use-can'
import { asked } from '@/features/hr/shared/list-counts'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import type { useSearchText } from '@/features/hr/shared/use-search-text'
import { tabCounts, tabQuery, type EmployeeTab } from './employee-tabs'
import { usableTask, type EmployeeTaskSlug } from './employee-tasks'

/** What the URL of the list says. */
export type EmployeeListFilters = Readonly<{
  /** The selected tab from the URL; undefined = Current, the default. */
  status: LifecycleStatus | undefined
  /** The site filter from the URL: '' = all sites, `notAssignedSite` or a site id. */
  site: string
  /** The dashboard task from the URL. */
  task?: EmployeeTaskSlug
  /** undefined = newest first. */
  sort: Exclude<EmployeeSort, 'Newest'> | undefined
  page: number
}>

/** The named filter and the site that count for this member, whatever the link says. */
function useListScope(site: string, task: EmployeeTaskSlug | undefined) {
  const company = useTenants()?.active
  const limited = useSiteLimited()
  // A task the member may not use leaves the default list: not named, and nothing requested for it.
  const focus = usableTask(task, company?.permissions, limited)
  // AC-55.12: the server has nobody without a site for a limited member, so that filter of a link means all sites.
  const chosenSite = limited && site === notAssignedSite ? '' : site

  // A site id the active-site list does not know (a stale link) means all sites, so the list waits for that list. Without
  // `sites.read`, or when the list cannot be loaded, the id is sent as it is. A task ignores the site.
  const canReadSites = useCan('sites.read')
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false), enabled: canReadSites })
  const isId = !focus && chosenSite !== '' && chosenSite !== notAssignedSite
  const unknown = isId && sites.data !== undefined && !sites.data.some((s) => s.id === chosenSite)

  return {
    company,
    limited,
    focus,
    siteId: unknown ? '' : chosenSite,
    waiting: isId && canReadSites && sites.isPending,
  }
}

/** The employee list the URL and the typed search ask for, and what the page says about it. */
export function useEmployeeList({ status, site, task, sort, page }: EmployeeListFilters, search: ReturnType<typeof useSearchText>) {
  const { company, limited, focus, siteId, waiting } = useListScope(site, task)
  const term = search.committed.trim()
  const tab: EmployeeTab = status ?? 'Current'

  const query: EmployeeListQuery = {
    ...(focus ? { task: focus.task } : tabQuery(tab, siteId)),
    search: term || undefined,
    sort,
    page: page > 1 ? page : undefined,
  }
  const countsFor = JSON.stringify(focus ? [term, focus.task] : [term, siteId])
  // A task is the one named filter here, and the counts already depend on it.
  const totalFor = countsFor
  const employees = useQuery({
    queryKey: employeeListKey(query),
    queryFn: () => asked(listEmployees(query), { countsFor, totalFor }),
    placeholderData: keepPreviousData,
    enabled: !waiting,
  })

  const { data } = employees
  // The rows are those of the text typed. A click on a box takes the focus out of the field, which sends the search at once: a
  // box that was still on would then act on the previous rows, or lose the click.
  const ready = !employees.isPlaceholderData && search.text.trim() === term
  const stale = data?.countsFor !== countsFor
  // The selected tab's count; under a task, everything the task lists.
  let shown: number | undefined
  if (focus) shown = data?.totalFor === totalFor ? Number(data.totalCount) : undefined
  else if (data && !stale) shown = Number(data.counts[tabCounts[tab]])
  const nobody = !term && !focus && !siteId && !!data && !stale && Object.values(data.counts).every((count) => Number(count) === 0)

  return { company, limited, focus, siteId, term, tab, query, employees, ready, stale, shown, nobody }
}
