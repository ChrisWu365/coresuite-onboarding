import { RightToWorkGroup, TaxAndBankGroup } from '@/features/hr/shared/onboarding-summary'
import type { EmployeeDetail } from './employees-api'

/** AC-17.15a: the payroll and right-to-work details copied at activation, read-only and shown like the candidate page (AC-10.16). */
export function EmployeePayrollCard({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const payroll = employee.payroll
  return (
    <section aria-label="Payroll & right to work" className="flex flex-col gap-4 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-base font-semibold">Payroll &amp; right to work</h2>
      {payroll ? (
        <div className="flex flex-col gap-6">
          <RightToWorkGroup workRightsStatus={payroll.workRightsStatus} visaExpiryDate={payroll.visaExpiryDate} expired={payroll.visaExpired} />
          <TaxAndBankGroup o={payroll} />
        </div>
      ) : (
        <p className="text-sm text-slate-600">No payroll or right-to-work details were recorded for this employee.</p>
      )}
    </section>
  )
}
