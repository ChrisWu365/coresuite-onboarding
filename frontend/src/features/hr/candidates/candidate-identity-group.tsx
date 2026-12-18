import { Field } from '@/components/ui/field'
import { DetailGroup } from '@/features/hr/shared/detail-group'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { useShown } from '@/features/hr/shared/use-shown'
import { NoAccess } from '@/features/hr/shared/withheld'
import type { CandidateDetail } from './candidates-api'
import { showCandidatePersonal } from './candidate-show-api'

/** The identity group: names and contact are always shown; date of birth and address are masked until Show (AC-41.2) and replaced by the no-access note when withheld (AC-31.13). */
export function CandidateIdentityGroup({ candidate: c, withheld }: Readonly<{ candidate: CandidateDetail; withheld: boolean }>) {
  const o = c.onboarding
  const shown = useShown(async () => (await showCandidatePersonal(c.id, 'Identity')).identity)
  const v = shown.values
  const dob = v ? (v.dateOfBirth ? formatDate(v.dateOfBirth) : null) : c.dateOfBirthMasked
  return (
    <DetailGroup title="Identity" what="identity details" show={!withheld && (c.dateOfBirthMasked || c.addressMasked) ? shown : undefined} after={withheld && <NoAccess label="Date of birth and address" />}>
      <Field label="Legal first name">{o.legalFirstName}</Field>
      <Field label="Legal middle name">{o.legalMiddleName}</Field>
      <Field label="Legal last name">{o.legalLastName}</Field>
      {!withheld && <Field label="Date of birth">{dob}</Field>}
      {!withheld && <Field label="Address">{v ? v.address : c.addressMasked}</Field>}
      <Field label="Mobile phone">{c.phone}</Field>
      <Field label="Emergency contact name">{c.emergencyContactName}</Field>
      <Field label="Emergency contact relationship">{c.emergencyContactRelationship}</Field>
      <Field label="Emergency contact phone">{c.emergencyContactPhone}</Field>
    </DetailGroup>
  )
}
