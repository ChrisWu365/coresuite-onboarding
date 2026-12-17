import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { maskAddress, maskDate } from '@/features/hr/shared/mask'
import { RevealToggle, useReveal } from '@/features/hr/shared/reveal-toggle'
import { isWithheld, NoAccess } from '@/features/hr/shared/withheld'
import type { EmployeeDetail } from './employees-api'

type Props = Readonly<{ employee: EmployeeDetail }>

const dateOfBirthText = (e: EmployeeDetail, shown: boolean) => {
  if (!e.dateOfBirth) return null
  return shown ? formatDate(e.dateOfBirth) : maskDate(e.dateOfBirth)
}

const addressText = (e: EmployeeDetail, shown: boolean) => {
  if (!e.address) return null
  return shown ? e.address : maskAddress(e.address)
}

/** Side-panel rows: label beside value, an empty value reads "Not provided". AC-28.2: date of birth and address are partly masked until Show.
 * AC-31.13: with `Personal` withheld one row says so for both, with no Show. */
export function EmployeePersonalCard({ employee: e }: Props) {
  const reveal = useReveal()
  const withheld = isWithheld(e.withheld, 'Personal')
  return (
    <Card aria-label="Personal details">
      <CardHeader title="Personal details" actions={!withheld && (e.dateOfBirth || e.address) && <RevealToggle what="personal details" shown={reveal.shown} onToggle={reveal.toggle} />} />
      <CardContent className="py-2">
        <dl>
          {withheld ? (
            <Field layout="inline" label="Date of birth and address">
              <NoAccess />
            </Field>
          ) : (
            <>
              <Field layout="inline" label="Date of birth">
                {dateOfBirthText(e, reveal.shown)}
              </Field>
              <Field layout="inline" label="Address">
                {addressText(e, reveal.shown)}
              </Field>
            </>
          )}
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
