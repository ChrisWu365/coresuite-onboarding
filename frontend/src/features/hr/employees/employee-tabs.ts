import type { EmployeeListQuery, LifecycleStatus } from '@/api/employees-list-api'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'

/** "Current" is every employee who is not Inactive; the other tabs are one lifecycle status each. */
export type EmployeeTab = 'Current' | LifecycleStatus

export const tabLabels: Record<EmployeeTab, string> = {
  Current: 'Current',
  Active: 'Active',
  OnboardingInProgress: 'Onboarding',
  OffboardingInProgress: 'Offboarding',
  Inactive: 'Inactive',
}
export const employeeTabs = Object.keys(tabLabels) as EmployeeTab[]

/** Which of the server's counts belongs to which tab. */
export const tabCounts = {
  Current: 'current',
  Active: 'active',
  OnboardingInProgress: 'onboardingInProgress',
  OffboardingInProgress: 'offboardingInProgress',
  Inactive: 'inactive',
} as const satisfies Record<EmployeeTab, string>

/** The API's filters for a tab and the site filter ('' = all sites). */
export function tabQuery(tab: EmployeeTab, site: string): EmployeeListQuery {
  return {
    ...(tab === 'Current' ? { currentOnly: true } : { lifecycleStatus: tab }),
    ...(site === notAssignedSite ? { withoutSite: true } : { siteId: site || undefined }),
  }
}
