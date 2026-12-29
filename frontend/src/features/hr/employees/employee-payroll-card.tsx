import { useState } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Alert } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { RightToWorkGroup, TaxAndBankGroup } from '@/features/hr/shared/personal-groups'
import { isWithheld } from '@/features/hr/shared/withheld'
import { showEmployeePersonal } from './employee-show-api'
import type { EmployeeDetail } from './employees-api'
import { RightToWorkDialog } from './right-to-work-dialog'

const nothingRecorded = { irdNumberMasked: null, taxCodeProvided: null, kiwiSaverProvided: null, bankAccountMasked: null }

/**
 * AC-17.15a: the right to work, which HR may correct (AC-56.1), and the tax and bank details copied at activation, read-only.
 * Each group shows its full values only after its own Show (AC-41.2).
 */
export function EmployeePayrollCard({ employee }: Readonly<{ employee: EmployeeDetail }>) {
  const payroll = employee.payroll
  const personal = isWithheld(employee.withheld, 'Personal')
  const mayEdit = useCan('employees.manage', 'sensitive_data.read') && !personal
  const [editing, setEditing] = useState(false)
  // Kept here, not in the dialog: the card stays mounted when the dialog closes (AC-56.9).
  const [clash, setClash] = useState(false)
  const status = payroll?.workRightsStatus ?? null

  const edit = () => {
    setClash(false)
    setEditing(true)
  }

  return (
    <Card aria-label="Payroll & right to work">
      <CardHeader title="Payroll & right to work" />
      <CardContent className="flex flex-col gap-4">
        {clash && (
          <Alert tone="danger" title="This employee was changed after you opened the page">
            Nothing was saved. Check the details and edit them again.
          </Alert>
        )}
        <RightToWorkGroup
          // A saved change drops a full date that is still shown.
          key={employee.version}
          compact
          workRightsStatus={status}
          missingStatus="Not recorded"
          visaExpiryMasked={payroll?.visaExpiryMasked ?? null}
          expired={payroll?.visaExpired === true}
          expiresSoon={payroll?.visaExpiresSoon === true}
          withheld={personal}
          note={status || mayEdit ? undefined : 'To enter it, a member needs access to manage employees and to personal details.'}
          action={
            mayEdit && (
              <Button type="button" variant="secondary" size="sm" aria-label="Edit right to work" onClick={edit}>
                Edit
              </Button>
            )
          }
          load={async () => (await showEmployeePersonal(employee.id, 'RightToWork', 'Show')).rightToWork}
        />
        <TaxAndBankGroup
          compact
          o={payroll ?? nothingRecorded}
          withheld={personal}
          badge={<Badge tone="neutral">Read-only</Badge>}
          emptyNote="No payroll details were recorded for this employee."
          load={async () => (await showEmployeePersonal(employee.id, 'TaxAndBank', 'Show')).taxAndBank}
        />
      </CardContent>
      {editing && (
        <RightToWorkDialog
          employee={employee}
          onClose={() => setEditing(false)}
          onClash={() => {
            setEditing(false)
            setClash(true)
          }}
        />
      )}
    </Card>
  )
}
