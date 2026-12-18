import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { RightToWorkGroup, TaxAndBankGroup } from '@/features/hr/shared/personal-groups'
import { isWithheld } from '@/features/hr/shared/withheld'
import { showEmployeePersonal } from './employee-show-api'
import type { EmployeeDetail } from './employees-api'

/** AC-17.15a: the payroll and right-to-work details copied at activation, read-only and shown like the candidate page (AC-10.16). Each group shows its full values only after its own Show (AC-41.2). */
export function EmployeePayrollCard({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const payroll = employee.payroll
  const personal = isWithheld(employee.withheld, 'Personal')
  return (
    <Card aria-label="Payroll & right to work">
      <CardHeader title="Payroll & right to work" actions={<Badge tone="neutral">Read-only</Badge>} />
      {payroll ? (
        <CardContent className="flex flex-col gap-4">
          <RightToWorkGroup
            compact
            workRightsStatus={payroll.workRightsStatus}
            visaExpiryMasked={payroll.visaExpiryMasked}
            expired={payroll.visaExpired === true}
            withheld={personal}
            load={async () => (await showEmployeePersonal(employee.id, 'RightToWork', 'Show')).rightToWork}
          />
          <TaxAndBankGroup compact o={payroll} withheld={personal} load={async () => (await showEmployeePersonal(employee.id, 'TaxAndBank', 'Show')).taxAndBank} />
        </CardContent>
      ) : (
        <EmptyState title="No payroll or right-to-work details were recorded for this employee." />
      )}
    </Card>
  )
}
