import type { ReactNode } from 'react'
import type { components } from '@/api/schema'
import { Field } from '@/components/ui/field'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { healthQuestions, kiwiSaverOptions, labelOf, workRightsOptions } from '@/features/hr/shared/onboarding-labels'
import type { PortalForm } from './portal-api'
import { isVisaStatus } from '@/features/hr/shared/visa-date'

type Onboarding = components['schemas']['OnboardingDetails']

function Group({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section aria-label={title} className="flex flex-col gap-3">
      <h3 className="text-sm font-semibold text-foreground">{title}</h3>
      <dl className="flex flex-col">{children}</dl>
    </section>
  )
}

/**
 * Step 5 of the candidate's own wizard: everything they entered, in full. The candidate sees their own entries, so nothing is
 * masked or logged here (slice 41 covers the administrator's pages only); the admin screens use their own groups.
 */
export function ReviewSummary({ source: s }: Readonly<{ source: PortalForm }>) {
  const o: Onboarding = s.onboarding
  return (
    <div className="flex flex-col gap-6">
      <Group title="Identity">
        <Field label="Legal first name" layout="inline">{o.legalFirstName}</Field>
        <Field label="Legal middle name" layout="inline">{o.legalMiddleName}</Field>
        <Field label="Legal last name" layout="inline">{o.legalLastName}</Field>
        <Field label="Date of birth" layout="inline">{s.dateOfBirth ? formatDate(s.dateOfBirth) : null}</Field>
        <Field label="Address" layout="inline">{s.address}</Field>
        <Field label="Mobile phone" layout="inline">{s.phone}</Field>
        <Field label="Emergency contact name" layout="inline">{s.emergencyContactName}</Field>
        <Field label="Emergency contact relationship" layout="inline">{s.emergencyContactRelationship}</Field>
        <Field label="Emergency contact phone" layout="inline">{s.emergencyContactPhone}</Field>
      </Group>
      <Group title="Right to work">
        <Field label="Status" layout="inline">{o.workRightsStatus ? labelOf(workRightsOptions, o.workRightsStatus) : null}</Field>
        {(o.visaExpiryDate || isVisaStatus(o.workRightsStatus)) && (
          <Field label="Visa expiry date" layout="inline">{o.visaExpiryDate ? formatDate(o.visaExpiryDate) : null}</Field>
        )}
      </Group>
      <Group title="Tax and bank">
        <Field label="IRD number" layout="inline">{o.irdNumber}</Field>
        <Field label="Tax code" layout="inline">{o.taxCode}</Field>
        <Field label="KiwiSaver" layout="inline">{o.kiwiSaverStatus ? labelOf(kiwiSaverOptions, o.kiwiSaverStatus) : null}</Field>
        {o.kiwiSaverRate != null && <Field label="KiwiSaver rate" layout="inline">{`${Number(o.kiwiSaverRate)} %`}</Field>}
        <Field label="Bank account" layout="inline">{o.bankAccount}</Field>
      </Group>
      <Group title="Health declarations">
        {healthQuestions.map(({ key, label }) => {
          const answer = o.health?.[key]
          return (
            <Field key={key} label={label} layout="inline">
              {answer && (
                <span>
                  {answer.yes ? 'Yes' : 'No'}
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
