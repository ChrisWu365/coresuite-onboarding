import { useSiteAssignments } from './use-site-assignments'

/** "N active": the people currently assigned to a site, counted from the same assignments the card below lists ("—" until they load). */
export function ActiveAssignmentCount({ siteId }: Readonly<{ siteId: string }>) {
  const { data } = useSiteAssignments(siteId)
  return data ? `${data.filter((assignment) => assignment.isActive).length} active` : '—'
}
