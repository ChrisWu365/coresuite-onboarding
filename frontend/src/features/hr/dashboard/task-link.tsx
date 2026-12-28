import { Link } from '@tanstack/react-router'
import type { ReactNode } from 'react'
import type { DashboardTask } from './dashboard-api'

type Props = Readonly<{ task: DashboardTask; className: string; children: ReactNode }>

/** Where each kind of task is handled; a single subject opens that record (AC-23.3, AC-23.4). */
export function TaskLink({ task, className, children }: Props) {
  const single = Number(task.count) === 1 ? task.subjectId : null
  switch (task.kind) {
    case 'LinkExpired':
      return single ? (
        <Link to="/app/candidates/$candidateId" params={{ candidateId: single }} className={className}>{children}</Link>
      ) : (
        <Link to="/app/candidates" className={className}>{children}</Link>
      )
    case 'ToReview':
      return <Link to="/app/candidates" search={{ status: 'PendingReview' }} className={className}>{children}</Link>
    case 'ReadyToActivate':
      return <Link to="/app/candidates" search={{ status: 'ReadyForActivation' }} className={className}>{children}</Link>
    case 'VisaExpired':
      return single ? (
        <Link to="/app/employees/$employeeId" params={{ employeeId: single }} className={className}>{children}</Link>
      ) : (
        <Link to="/app/employees" className={className}>{children}</Link>
      )
    case 'LastDayPassed':
      return single ? (
        <Link to="/app/employees/$employeeId" params={{ employeeId: single }} className={className}>{children}</Link>
      ) : (
        <Link to="/app/employees" search={{ status: 'OffboardingInProgress' }} className={className}>{children}</Link>
      )
    case 'EmailFailed':
      return <Link to="/app/email-outbox" search={{ status: 'Failed' }} className={className}>{children}</Link>
    case 'ContractsAwaitingSignature':
      return <Link to="/app/contracts" className={className}>{children}</Link>
    case 'HsOutstanding':
      return <Link to="/app/hs-documents" className={className}>{children}</Link>
  }
}
