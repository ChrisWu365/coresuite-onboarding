import type { ReactNode } from 'react'
import { Link } from '@tanstack/react-router'
import { Mail, MapPin, Pencil, Phone } from 'lucide-react'
import { DetailHeader, Fact } from '@/components/layout/detail-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { isWithheld } from '@/features/hr/shared/withheld'
import { OffboardingActions } from './offboarding-actions'
import type { EmployeeDetail } from './employees-api'

type Props = Readonly<{ employee: EmployeeDetail; breadcrumb: readonly ReactNode[]; onEdit: () => void }>

/** AC-26.6: a " · " separator and a link to the other record of a rehired person. */
function EmployeeRecordLink({ label, link }: Readonly<{ label: string; link: NonNullable<EmployeeDetail['rehireOf']> }>) {
  return (
    <>
      {' · '}
      <Link to="/app/employees/$employeeId" params={{ employeeId: link.id }} className="font-medium text-accent hover:underline">
        {`${label} ${link.fullName}`}
      </Link>
    </>
  )
}

/** AC-55.27: a withheld phone says from when it shows; it is never "Not provided". */
function PhoneFact({ employee: e }: Readonly<{ employee: EmployeeDetail }>) {
  if (isWithheld(e.withheld, 'Contact')) {
    return <span className="font-normal text-muted-foreground">{e.contactFrom ? `From ${formatDate(e.contactFrom)}` : 'Hidden'}</span>
  }
  return e.phone || <span className="font-normal text-muted-foreground">Not provided</span>
}

/** AC-22.5: identity, status, where they work and how to reach them, and the page's actions. */
export function EmployeeHeader({ employee: e, breadcrumb, onEdit }: Props) {
  const sites = e.assignments.filter((assignment) => assignment.isActive)
  const canManage = useCan('employees.manage')
  const canOpenCandidate = useCan('candidates.read')
  return (
    <DetailHeader
      breadcrumb={[...breadcrumb, <span key="current">{e.fullName}</span>]}
      name={e.fullName}
      badges={<StatusBadge kind="employee" status={e.lifecycleStatus} />}
      subline={
        <>
          <span>{e.positionTitle}</span>
          {e.startDate && (
            <>
              {' · started '}
              <span>{formatDate(e.startDate)}</span>
            </>
          )}
          {/* With the records withheld a missing candidate link says nothing about where the person came from. */}
          {!e.candidateId && !isWithheld(e.withheld, 'Records') && (
            <>
              {' · '}
              <span>Imported from a spreadsheet</span>
            </>
          )}
          {e.candidateId && canOpenCandidate && (
            <>
              {' · '}
              <Link to="/app/candidates/$candidateId" params={{ candidateId: e.candidateId }} className="font-medium text-accent hover:underline">
                Candidate record
              </Link>
            </>
          )}
          {e.rehireOf && <EmployeeRecordLink label="Rehire of" link={e.rehireOf} />}
          {e.rehiredAs && <EmployeeRecordLink label="Rehired as" link={e.rehiredAs} />}
        </>
      }
      actions={
        <>
          <OffboardingActions employee={e} />
          {canManage && (
            <Button onClick={onEdit}>
              <Pencil className="size-4" />
              Edit profile
            </Button>
          )}
        </>
      }
      facts={
        <>
          <Fact icon={Phone} label="Phone">
            <PhoneFact employee={e} />
          </Fact>
          <Fact icon={Mail} label="Email">
            {e.email}
          </Fact>
          <Fact icon={MapPin} label="Sites">
            {sites.length ? (
              <span className="inline-flex flex-wrap gap-1">
                {sites.map((site) => (
                  <Chip key={site.id}>{site.siteName}</Chip>
                ))}
              </span>
            ) : (
              <span className="text-warning">Not assigned</span>
            )}
          </Fact>
        </>
      }
    />
  )
}
