import type { ReactNode } from 'react'
import type { components } from '@/api/schema'
import { DetailField } from './detail-field'
import { formatDate } from './format-date-time'
import { healthQuestions, kiwiSaverOptions, labelOf, workRightsOptions } from './onboarding-labels'

type Schemas = components['schemas']

/** The flat personal fields plus the wizard's grouped answers: what both the portal form and the admin detail carry. */
export type OnboardingSource = Pick<
  Schemas['CandidateDetail'],
  'dateOfBirth' | 'phone' | 'address' | 'emergencyContactName' | 'emergencyContactPhone' | 'emergencyContactRelationship' | 'onboarding'
>

function Group({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section aria-label={title} className="flex flex-col gap-3">
      <h3 className="text-sm font-semibold">{title}</h3>
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{children}</dl>
    </section>
  )
}

const flagClass = 'ml-2 inline-flex rounded-full border px-2 py-0.5 text-xs font-medium'

type Onboarding = OnboardingSource['onboarding']

/** The right-to-work fields, shown the same way on the candidate (AC-10.16) and, read-only, on the employee (AC-17.15a). */
export function RightToWorkGroup({
  workRightsStatus,
  visaExpiryDate,
  expired = false,
}: Readonly<{ workRightsStatus: Onboarding['workRightsStatus']; visaExpiryDate: Onboarding['visaExpiryDate']; expired?: boolean }>) {
  return (
    <Group title="Right to work">
      <DetailField label="Status">{workRightsStatus ? labelOf(workRightsOptions, workRightsStatus) : null}</DetailField>
      {(visaExpiryDate || workRightsStatus === 'WorkVisa' || workRightsStatus === 'StudentVisa') && (
        <DetailField label="Visa expiry date">
          {visaExpiryDate && (
            <span className={expired ? 'font-medium text-rose-700' : undefined}>
              {formatDate(visaExpiryDate)}
              {expired && <span className={`${flagClass} border-rose-200 bg-rose-50 text-rose-700`}>Expired</span>}
            </span>
          )}
        </DetailField>
      )}
    </Group>
  )
}

type TaxAndBank = Pick<Onboarding, 'irdNumber' | 'taxCode' | 'kiwiSaverStatus' | 'kiwiSaverRate' | 'bankAccount'>

export function TaxAndBankGroup({ o }: Readonly<{ o: TaxAndBank }>) {
  return (
    <Group title="Tax and bank">
      <DetailField label="IRD number">{o.irdNumber}</DetailField>
      <DetailField label="Tax code">{o.taxCode}</DetailField>
      <DetailField label="KiwiSaver">{o.kiwiSaverStatus ? labelOf(kiwiSaverOptions, o.kiwiSaverStatus) : null}</DetailField>
      {o.kiwiSaverRate != null && <DetailField label="KiwiSaver rate">{`${Number(o.kiwiSaverRate)} %`}</DetailField>}
      <DetailField label="Bank account">{o.bankAccount}</DetailField>
    </Group>
  )
}

/**
 * Everything the candidate entered, grouped like the wizard. With `highlight` (the admin view) the health answers
 * that need a follow-up and an expired visa stand out. IRD number and bank account are shown in full: payroll needs them.
 */
export function OnboardingSummary({ source: s, highlight = false }: Readonly<{ source: OnboardingSource; highlight?: boolean }>) {
  const o = s.onboarding
  const expired = highlight && o.visaExpired
  return (
    <div className="flex flex-col gap-6">
      <Group title="Identity">
        <DetailField label="Legal first name">{o.legalFirstName}</DetailField>
        <DetailField label="Legal middle name">{o.legalMiddleName}</DetailField>
        <DetailField label="Legal last name">{o.legalLastName}</DetailField>
        <DetailField label="Date of birth">{s.dateOfBirth ? formatDate(s.dateOfBirth) : null}</DetailField>
        <DetailField label="Address">{s.address}</DetailField>
        <DetailField label="Mobile phone">{s.phone}</DetailField>
        <DetailField label="Emergency contact name">{s.emergencyContactName}</DetailField>
        <DetailField label="Emergency contact relationship">{s.emergencyContactRelationship}</DetailField>
        <DetailField label="Emergency contact phone">{s.emergencyContactPhone}</DetailField>
      </Group>
      <RightToWorkGroup workRightsStatus={o.workRightsStatus} visaExpiryDate={o.visaExpiryDate} expired={expired} />
      <TaxAndBankGroup o={o} />
      <Group title="Health declarations">
        {healthQuestions.map(({ key, label }) => {
          const answer = o.health?.[key]
          const flagged = highlight && answer?.needsFollowUp
          return (
            <DetailField key={key} label={label}>
              {answer && (
                <span className={flagged ? 'block rounded-md border border-amber-200 bg-amber-50 px-2 py-1 text-amber-800' : undefined}>
                  {answer.yes ? 'Yes' : 'No'}
                  {flagged && <span className={`${flagClass} border-amber-300 bg-amber-100`}>Needs follow-up</span>}
                  {answer.details && <span className="block text-slate-700">{answer.details}</span>}
                </span>
              )}
            </DetailField>
          )
        })}
      </Group>
    </div>
  )
}
