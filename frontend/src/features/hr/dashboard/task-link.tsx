import { Link, type LinkProps } from '@tanstack/react-router'
import type { ReactNode } from 'react'
import type { PermissionKey } from '@/api/me-api'
import { useTenants } from '@/components/layout/tenant-context'
import type { DashboardTask, DashboardTaskKind } from './dashboard-api'

type Target = Readonly<{
  /** The list with exactly the people counted. */
  list: Pick<LinkProps, 'to' | 'search'>
  /** The page of the one person, for a task about people. */
  person?: 'candidate' | 'employee'
  /** What opening the list needs besides the person page's own permission. */
  listNeeds?: PermissionKey
}>

const targets: Record<DashboardTaskKind, Target> = {
  LinkExpired: { person: 'candidate', list: { to: '/app/candidates', search: { task: 'link-expired' } } },
  ToReview: { person: 'candidate', list: { to: '/app/candidates', search: { status: 'PendingReview' } } },
  ReadyToActivate: { person: 'candidate', list: { to: '/app/candidates', search: { status: 'ReadyForActivation' } } },
  VisaExpired: { person: 'employee', list: { to: '/app/employees', search: { task: 'visa-expired' } }, listNeeds: 'sensitive_data.read' },
  VisaExpiresSoon: { person: 'employee', list: { to: '/app/employees', search: { task: 'visa-expires-soon' } }, listNeeds: 'sensitive_data.read' },
  RightToWorkMissing: { person: 'employee', list: { to: '/app/employees', search: { task: 'right-to-work-missing' } } },
  LastDayPassed: { person: 'employee', list: { to: '/app/employees', search: { task: 'last-day-passed' } } },
  ContractsAwaitingSignature: { person: 'employee', list: { to: '/app/employees', search: { task: 'contract-unsigned' } }, listNeeds: 'contracts.read' },
  HsOutstanding: { person: 'employee', list: { to: '/app/employees', search: { task: 'hs-outstanding' } }, listNeeds: 'hs.read' },
  HsMissing: { person: 'employee', list: { to: '/app/employees', search: { task: 'hs-missing' } }, listNeeds: 'hs.read' },
  EmailFailed: { list: { to: '/app/email-outbox', search: { status: 'Failed' } }, listNeeds: 'emails.read' },
}

const pageNeeds = { candidate: 'candidates.read', employee: 'employees.read' } as const

type Props = Readonly<{ task: DashboardTask; className: string; children: ReactNode }>

/**
 * Where each kind of task is handled: one person opens their page, more open the list filtered to them (AC-47.4, AC-47.5).
 * A target the member cannot open is shown without a link (AC-47.10).
 */
export function TaskLink({ task, className, children }: Props) {
  const held = useTenants()?.active.permissions
  const target = targets[task.kind]
  const single = target.person && Number(task.count) === 1 ? task.subjectId : null
  const needs = [target.person && pageNeeds[target.person], single ? undefined : target.listNeeds]
  if (needs.some((permission) => permission && !held?.includes(permission))) return <div className={className}>{children}</div>
  if (single) {
    return target.person === 'candidate' ? (
      <Link to="/app/candidates/$candidateId" params={{ candidateId: single }} className={className}>{children}</Link>
    ) : (
      <Link to="/app/employees/$employeeId" params={{ employeeId: single }} className={className}>{children}</Link>
    )
  }
  return <Link {...target.list} className={className}>{children}</Link>
}
