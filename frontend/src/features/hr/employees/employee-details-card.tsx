import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Field } from '@/components/ui/field'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { RevealToggle, ShowFailure } from '@/features/hr/shared/reveal-toggle'
import { useShown } from '@/features/hr/shared/use-shown'
import { isWithheld, NoAccess } from '@/features/hr/shared/withheld'
import { showEmployeePersonal } from './employee-show-api'
import type { EmployeeDetail } from './employees-api'

type Props = Readonly<{ employee: EmployeeDetail }>

/** Side-panel rows: label beside value, an empty value reads "Not provided". AC-41.1 / AC-41.2: date of birth and address come masked from the server and in full after Show.
 * AC-31.13: with `Personal` withheld one row says so for both, with no Show. */
export function EmployeePersonalCard({ employee: e }: Props) {
  const shown = useShown(async () => (await showEmployeePersonal(e.id, 'PersonalDetails', 'Show')).personalDetails)
  const withheld = isWithheld(e.withheld, 'Personal')
  const v = shown.values
  const dob = v ? (v.dateOfBirth ? formatDate(v.dateOfBirth) : null) : e.dateOfBirthMasked
  return (
    <Card aria-label="Personal details">
      <CardHeader title="Personal details" actions={!withheld && (e.dateOfBirthMasked || e.addressMasked) && <RevealToggle what="personal details" shown={shown} />} />
      <CardContent className="py-2">
        <dl>
          {withheld ? (
            <Field layout="inline" label="Date of birth and address">
              <NoAccess />
            </Field>
          ) : (
            <>
              <Field layout="inline" label="Date of birth">
                {dob}
              </Field>
              <Field layout="inline" label="Address">
                {v ? v.address : e.addressMasked}
              </Field>
            </>
          )}
        </dl>
        <ShowFailure shown={shown} />
      </CardContent>
    </Card>
  )
}

export function EmployeeEmergencyCard({ employee: e }: Props) {
  if (isWithheld(e.withheld, 'Contact')) {
    const from = e.contactFrom ? `, ${formatDate(e.contactFrom)}` : ''
    return (
      <Card aria-label="Emergency contact">
        <CardHeader title="Emergency contact" />
        <CardContent>
          <p className="text-[13px] text-muted-foreground">{`Phone and emergency contact show from the first day at your site${from}.`}</p>
        </CardContent>
      </Card>
    )
  }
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
            <Field layout="inline" label="Last day">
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
