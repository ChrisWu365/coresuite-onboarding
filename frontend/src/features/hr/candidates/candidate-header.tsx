import { Link } from '@tanstack/react-router'
import type { ReactNode } from 'react'
import { DetailHeader } from '@/components/layout/detail-header'
import { useCan } from '@/components/layout/use-can'
import { Badge } from '@/components/ui/badge'
import { isWithheld } from '@/features/hr/shared/withheld'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { CandidateActions } from './candidate-actions'
import { CandidateProgress } from './candidate-progress'
import type { CandidateDetail } from './candidates-api'

type Props = Readonly<{ candidate: CandidateDetail; breadcrumb: readonly ReactNode[] }>

/** AC-22.16: "job role · $rate per hour · starts date", skipping what the candidate record does not have. */
function subline(c: CandidateDetail): string {
  return [
    c.positionTitle,
    c.payRate == null || isWithheld(c.withheld, 'Pay') ? undefined : `$${Number(c.payRate).toFixed(2)} per hour`,
    c.startDate ? `starts ${formatDate(c.startDate)}` : undefined,
  ]
    .filter(Boolean)
    .join(' · ')
}

/** Identity, status, the actions legal today and the onboarding progress. */
export function CandidateHeader({ candidate: c, breadcrumb }: Props) {
  const canOpenEmployee = useCan('employees.read')
  return (
    <DetailHeader
      breadcrumb={[...breadcrumb, <span key="current">{c.fullName}</span>]}
      name={c.fullName}
      badges={
        <>
          <StatusBadge kind="candidate" status={c.status} />
          {c.convertedEmployeeId && <Badge tone="success">Activated</Badge>}
          {c.convertedEmployeeId && canOpenEmployee && (
            <Link to="/employees/$employeeId" params={{ employeeId: c.convertedEmployeeId }} className="font-medium text-accent hover:underline">
              Employee record
            </Link>
          )}
        </>
      }
      subline={subline(c)}
      actions={<CandidateActions candidate={c} />}
    >
      <CandidateProgress candidate={c} />
    </DetailHeader>
  )
}
