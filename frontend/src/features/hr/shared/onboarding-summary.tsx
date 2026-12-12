import type { ReactNode } from 'react'
import type { components } from '@/api/schema'
import { Badge } from '@/components/ui/badge'
import { Field } from '@/components/ui/field'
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
      <h3 className="text-sm font-semibold text-foreground">{title}</h3>
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{children}</dl>
    </section>
  )
}

type Onboarding = OnboardingSource['onboarding']

/** The right-to-work fields, shown the same way on the candidate (AC-10.16) and, read-only, on the employee (AC-17.15a). */
export function RightToWorkGroup({
  workRightsStatus,
  visaExpiryDate,
  expired = false,
}: Readonly<{ workRightsStatus: Onboarding['workRightsStatus']; visaExpiryDate: Onboarding['visaExpiryDate']; expired?: boolean }>) {
  return (
    <Group title="Right to work">
      <Field label="Status">{workRightsStatus ? labelOf(workRightsOptions, workRightsStatus) : null}</Field>
      {(visaExpiryDate || workRightsStatus === 'WorkVisa' || workRightsStatus === 'StudentVisa') && (
        <Field label="Visa expiry date">
          {visaExpiryDate && (
            <span className={expired ? 'font-medium text-danger' : undefined}>
              {formatDate(visaExpiryDate)}
              {expired && (
                <Badge tone="danger" className="ml-2">
                  Expired
                </Badge>
              )}
            </span>
          )}
        </Field>
      )}
    </Group>
  )
}

type TaxAndBank = Pick<Onboarding, 'irdNumber' | 'taxCode' | 'kiwiSaverStatus' | 'kiwiSaverRate' | 'bankAccount'>

export function TaxAndBankGroup({ o }: Readonly<{ o: TaxAndBank }>) {
  return (
    <Group title="Tax and bank">
      <Field label="IRD number">{o.irdNumber}</Field>
      <Field label="Tax code">{o.taxCode}</Field>
      <Field label="KiwiSaver">{o.kiwiSaverStatus ? labelOf(kiwiSaverOptions, o.kiwiSaverStatus) : null}</Field>
      {o.kiwiSaverRate != null && <Field label="KiwiSaver rate">{`${Number(o.kiwiSaverRate)} %`}</Field>}
      <Field label="Bank account">{o.bankAccount}</Field>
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
        <Field label="Legal first name">{o.legalFirstName}</Field>
        <Field label="Legal middle name">{o.legalMiddleName}</Field>
        <Field label="Legal last name">{o.legalLastName}</Field>
        <Field label="Date of birth">{s.dateOfBirth ? formatDate(s.dateOfBirth) : null}</Field>
        <Field label="Address">{s.address}</Field>
        <Field label="Mobile phone">{s.phone}</Field>
        <Field label="Emergency contact name">{s.emergencyContactName}</Field>
        <Field label="Emergency contact relationship">{s.emergencyContactRelationship}</Field>
        <Field label="Emergency contact phone">{s.emergencyContactPhone}</Field>
      </Group>
      <RightToWorkGroup workRightsStatus={o.workRightsStatus} visaExpiryDate={o.visaExpiryDate} expired={expired} />
      <TaxAndBankGroup o={o} />
      <Group title="Health declarations">
        {healthQuestions.map(({ key, label }) => {
          const answer = o.health?.[key]
          const flagged = highlight && answer?.needsFollowUp
          return (
            <Field key={key} label={label}>
              {answer && (
                <span className={flagged ? 'block rounded-control border border-warning-border bg-warning-soft px-2 py-1' : undefined}>
                  {answer.yes ? 'Yes' : 'No'}
                  {flagged && (
                    <Badge tone="warning" className="ml-2">
                      Needs follow-up
                    </Badge>
                  )}
                  {answer.details && <span className="block text-body">{answer.details}</span>}
                </span>
              )}
            </Field>
          )
        })}
      </Group>
    </div>
  )
}
