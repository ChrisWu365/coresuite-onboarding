import type { EmployeeTask } from '@/api/employees-list-api'
import type { PermissionKey } from '@/api/me-api'

export type EmployeeTaskSlug = 'visa-expired' | 'visa-expires-soon' | 'right-to-work-missing' | 'last-day-passed' | 'contract-unsigned' | 'hs-outstanding' | 'hs-missing'

type TaskFilter = Readonly<{ task: EmployeeTask; name: string; permission?: PermissionKey; companyWide?: true }>

/** The dashboard tasks the list can show, with the permission each needs besides `employees.read` (AC-47.10). */
export const employeeTasks: Record<EmployeeTaskSlug, TaskFilter> = {
  'visa-expired': { task: 'VisaExpired', name: 'Visa expired', permission: 'sensitive_data.read' },
  // 90 days is `WorkRights.ExpiryWarningDays` on the server.
  'visa-expires-soon': { task: 'VisaExpiresSoon', name: 'Visa expires within 90 days', permission: 'sensitive_data.read' },
  'right-to-work-missing': { task: 'RightToWorkMissing', name: 'Right to work not recorded', companyWide: true },
  'last-day-passed': { task: 'LastDayPassed', name: 'Last day has passed', companyWide: true },
  'contract-unsigned': { task: 'ContractsAwaitingSignature', name: 'Contract awaiting signature', permission: 'contracts.read' },
  'hs-outstanding': { task: 'HsOutstanding', name: 'H&S acknowledgement outstanding', permission: 'hs.read' },
  'hs-missing': { task: 'HsMissing', name: 'Missing a mandatory H&S document', permission: 'hs.read' },
}

export const employeeTaskSlugs = Object.keys(employeeTasks) as EmployeeTaskSlug[]

/**
 * The filter the list may ask for. AC-47.10: not without the task's permission. AC-55.17: a limited member is refused the
 * tasks only HR can act on, also those that need no permission of their own.
 */
export function usableTask(slug: EmployeeTaskSlug | undefined, held: readonly PermissionKey[] | undefined, siteLimited: boolean): TaskFilter | undefined {
  const wanted = slug && employeeTasks[slug]
  if (!wanted || (siteLimited && wanted.companyWide)) return undefined
  return !wanted.permission || held?.includes(wanted.permission) ? wanted : undefined
}
