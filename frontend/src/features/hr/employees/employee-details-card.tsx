import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDate } from '@/features/hr/shared/format-date-time'
import type { EmployeeDetail } from './employees-api'

type Props = Readonly<{ employee: EmployeeDetail }>

/** Side-panel rows: label beside value, an empty value reads "Not provided". */
export function EmployeePersonalCard({ employee: e }: Props) {
  return (
    <Card aria-label="Personal details">
      <CardHeader title="Personal details" />
      <CardContent className="py-2">
        <dl>
          <Field layout="inline" label="Date of birth">
            {e.dateOfBirth ? formatDate(e.dateOfBirth) : null}
          </Field>
          <Field layout="inline" label="Address">
            {e.address || null}
          </Field>
        </dl>
      </CardContent>
    </Card>
  )
}

export function EmployeeEmergencyCard({ employee: e }: Props) {
  return (
    <Card aria-label="Emergency contact">
      <CardHeader title="Emergency contact" />
      <CardContent className="py-2">
        <dl>
          <Field layout="inline" label="Name">
            {e.emergencyContactName || null}
          </Field>
          <Field layout="inline" label="Relationship">
            {e.emergencyContactRelationship || null}
          </Field>
          <Field layout="inline" label="Phone">
            {e.emergencyContactPhone || null}
          </Field>
        </dl>
      </CardContent>
    </Card>
  )
}

/** The offboarding dates and notes, only once offboarding has been started. */
export function EmployeeOffboardingCard({ employee: e }: Props) {
  if (!e.offboardingDate && !e.endDate && !e.offboardingNotes) return null
  return (
    <Card aria-label="Offboarding">
      <CardHeader title="Offboarding" />
      <CardContent className="py-2">
        <dl>
          {e.offboardingDate && (
            <Field layout="inline" label="Offboarding date">
              {formatDate(e.offboardingDate)}
            </Field>
          )}
          {e.endDate && (
            <Field layout="inline" label="End date">
              {formatDate(e.endDate)}
            </Field>
          )}
          {e.offboardingNotes && (
            <Field layout="inline" label="Offboarding notes">
              <span className="break-words whitespace-pre-wrap">{e.offboardingNotes}</span>
            </Field>
          )}
        </dl>
      </CardContent>
    </Card>
  )
}
