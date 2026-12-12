import type { Employee, LifecycleStatus } from '@/api/employees-list-api'

/** "Current" is every employee who is not Inactive; the other tabs are one lifecycle status each. */
export type EmployeeTab = 'Current' | LifecycleStatus

/** The site filter value for employees without an active site assignment (never a site id). */
export const notAssignedSite = 'not-assigned'

type Criteria = Readonly<{ tab: EmployeeTab; search: string; siteId: string }>

const emptyCounts = (): Record<EmployeeTab, number> => ({
  Current: 0,
  Active: 0,
  OnboardingInProgress: 0,
  OffboardingInProgress: 0,
  Inactive: 0,
})

/**
 * Applies search (name, email or position) and the site filter to the one loaded list, then picks the tab's rows.
 * The counts are what each tab would show under the same search and site filter, so they never disagree with the rows.
 */
export function filterEmployees(employees: readonly Employee[], { tab, search, siteId }: Criteria) {
  const term = search.trim().toLowerCase()
  const counts = emptyCounts()
  const rows: Employee[] = []
  for (const employee of employees) {
    if (term && !`${employee.fullName}\n${employee.email}\n${employee.positionTitle}`.toLowerCase().includes(term)) continue
    if (siteId === notAssignedSite ? employee.activeSites.length > 0 : siteId && !employee.activeSites.some((site) => site.siteId === siteId)) continue
    counts[employee.lifecycleStatus]++
    if (employee.lifecycleStatus !== 'Inactive') counts.Current++
    if (tab === 'Current' ? employee.lifecycleStatus !== 'Inactive' : employee.lifecycleStatus === tab) rows.push(employee)
  }
  return { rows, counts }
}
