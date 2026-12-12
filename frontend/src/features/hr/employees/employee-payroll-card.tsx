import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { RightToWorkGroup, TaxAndBankGroup } from '@/features/hr/shared/onboarding-summary'
import type { EmployeeDetail } from './employees-api'

/** AC-17.15a: the payroll and right-to-work details copied at activation, read-only and shown like the candidate page (AC-10.16). */
export function EmployeePayrollCard({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const payroll = employee.payroll
  return (
    <Card aria-label="Payroll & right to work">
      <CardHeader title="Payroll & right to work" />
      {payroll ? (
        <CardContent className="flex flex-col gap-6">
          <RightToWorkGroup workRightsStatus={payroll.workRightsStatus} visaExpiryDate={payroll.visaExpiryDate} expired={payroll.visaExpired} />
          <TaxAndBankGroup o={payroll} />
        </CardContent>
      ) : (
        <EmptyState title="No payroll or right-to-work details were recorded for this employee." />
      )}
    </Card>
  )
}
