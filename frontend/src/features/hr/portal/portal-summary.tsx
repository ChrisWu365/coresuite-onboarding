import type { ReactNode } from 'react'
import { Field } from '@/components/ui/field'
import { documentTypeLabelByCode } from '@/features/hr/shared/document-types'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { healthQuestions, kiwiSaverOptions, labelOf, workRightsOptions } from '@/features/hr/shared/onboarding-labels'
import type { PortalSummary } from './portal-api'
import { SignedAcknowledgementDownload, SignedAgreementDownload } from './signed-agreement'

const statusText: Record<PortalSummary['status'], string> = {
  Draft: 'In progress',
  Invited: 'In progress',
  DetailsSubmitted: 'Submitted',
  PendingReview: 'Submitted — HR is reviewing your details',
  ContractReady: 'Your agreement is ready',
  ContractSigned: 'Agreement signed',
  ReadyForActivation: 'Submitted — waiting for HR to finish your onboarding',
  Active: 'Onboarding complete',
  Rejected: 'Closed',
}

function Group({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <section aria-label={title} className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
      <h2 className="text-base font-semibold">{title}</h2>
      <dl className="grid gap-4 sm:grid-cols-2">{children}</dl>
    </section>
  )
}

/** AC-11.12: only the last digits are ever received; the rest is bullets so the screen cannot hold the full number. */
const masked = (bullets: number, last: string | null) => (last ? `${'•'.repeat(bullets)}${last}` : null)

/**
 * AC-11.11 / AC-11.12 / AC-11.14 / AC-11.15: a read-only, mobile-first view of what a finished candidate submitted.
 * There is deliberately no form control and no edit or submit button here; the only downloads are the candidate's own signed agreement (AC-14.9) and H&S acknowledgement (AC-16.13).
 */
export function PortalSummaryView({ token, summary: s }: Readonly<{ token: string; summary: PortalSummary }>) {
  const visaStatus = s.workRightsStatus === 'WorkVisa' || s.workRightsStatus === 'StudentVisa'
  return (
    <>
      <section className="flex flex-col gap-2 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
        <h1 className="text-xl font-semibold">Your submitted details</h1>
        <p role="status" className="text-sm font-medium text-slate-800">
          {statusText[s.status]}
        </p>
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
          <dt className="text-slate-500">Preferred name</dt>
          <dd>{s.fullName}</dd>
          <dt className="text-slate-500">Job role</dt>
          <dd>{s.positionTitle}</dd>
          {s.submittedAt && (
            <>
              <dt className="text-slate-500">Submitted</dt>
              <dd>{formatDateTime(s.submittedAt)}</dd>
            </>
          )}
        </dl>
        <p className="text-xs text-slate-500">These details are read-only. Contact HR if something needs to change.</p>
      </section>
      {s.hasSignedHsAcknowledgement && (
        <section aria-label="Your onboarding is complete" className="flex flex-col gap-3 rounded-lg border border-emerald-200 bg-emerald-50 p-4 shadow-xs sm:p-6">
          <h2 className="text-base font-semibold">Your onboarding is complete</h2>
          {s.hasSignedAgreement && <SignedAgreementDownload token={token} />}
          <SignedAcknowledgementDownload token={token} />
        </section>
      )}
      {s.hasSignedAgreement && !s.hasSignedHsAcknowledgement && (
        <section aria-label="Your agreement is signed" className="flex flex-col gap-3 rounded-lg border border-emerald-200 bg-emerald-50 p-4 shadow-xs sm:p-6">
          <h2 className="text-base font-semibold">Your agreement is signed</h2>
          <SignedAgreementDownload token={token} />
        </section>
      )}
      <Group title="Your details">
        <Field label="Legal first name">{s.legalFirstName}</Field>
        <Field label="Legal middle name">{s.legalMiddleName}</Field>
        <Field label="Legal last name">{s.legalLastName}</Field>
        <Field label="Date of birth">{s.dateOfBirth ? formatDate(s.dateOfBirth) : null}</Field>
        <Field label="Address">{s.address}</Field>
        <Field label="Mobile phone">{s.phone}</Field>
        <Field label="Emergency contact name">{s.emergencyContactName}</Field>
        <Field label="Emergency contact relationship">{s.emergencyContactRelationship}</Field>
        <Field label="Emergency contact phone">{s.emergencyContactPhone}</Field>
      </Group>
      <Group title="Right to work">
        <Field label="Status">{s.workRightsStatus ? labelOf(workRightsOptions, s.workRightsStatus) : null}</Field>
        {(visaStatus || s.visaExpiryDate) && <Field label="Visa expiry date">{s.visaExpiryDate ? formatDate(s.visaExpiryDate) : null}</Field>}
      </Group>
      <Group title="Tax and bank">
        <Field label="IRD number">{masked(5, s.irdNumberLast3)}</Field>
        <Field label="Tax code">{s.taxCode}</Field>
        <Field label="KiwiSaver">{s.kiwiSaverStatus ? labelOf(kiwiSaverOptions, s.kiwiSaverStatus) : null}</Field>
        {s.kiwiSaverRate != null && <Field label="KiwiSaver rate">{`${Number(s.kiwiSaverRate)} %`}</Field>}
        <Field label="Bank account">{masked(4, s.bankAccountLast4)}</Field>
      </Group>
      <Group title="Health declarations">
        {healthQuestions.map(({ key, label }) => (
          <Field key={key} label={label}>
            {s.health ? (s.health[key] ? 'Yes' : 'No') : null}
          </Field>
        ))}
      </Group>
      <section aria-label="Documents" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs sm:p-6">
        <h2 className="text-base font-semibold">Documents</h2>
        {s.documents.length === 0 ? (
          <p className="text-sm text-slate-500">No documents uploaded.</p>
        ) : (
          <ul className="flex flex-col gap-2 text-sm">
            {s.documents.map((document, index) => (
              <li key={`${document.originalFileName}-${document.uploadedAt}-${index}`} className="flex flex-col gap-0.5">
                <span className="break-all font-medium">{document.originalFileName}</span>
                <span className="text-xs text-slate-500">
                  {documentTypeLabelByCode(document.documentTypeCode)}, uploaded {formatDateTime(document.uploadedAt)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>
    </>
  )
}
