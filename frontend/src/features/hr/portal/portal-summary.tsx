import { documentTypeLabelByCode } from '@/features/hr/shared/document-types'
import { formatDate, formatDateTime } from '@/features/hr/shared/format-date-time'
import { healthQuestions, kiwiSaverOptions, labelOf, workRightsOptions } from '@/features/hr/shared/onboarding-labels'
import { PortalCard } from '@/features/hr/shared/portal-states'
import type { PortalBlock, PortalSummary } from './portal-api'
import { SignedAcknowledgementDownload, SignedAgreementDownload } from './signed-agreement'
import { SuccessBanner } from './success-banner'
import { SummaryRows, type SummaryRow } from './summary-rows'
import { isVisaStatus } from '@/features/hr/shared/visa-date'

const statusText: Record<PortalSummary['status'], string> = {
  Draft: 'In progress',
  Invited: 'In progress',
  DetailsSubmitted: 'Submitted',
  PendingReview: 'Submitted — HR is reviewing your details',
  ContractReady: 'Your agreement is ready',
  ContractSigned: 'Agreement signed',
  ReadyForActivation: 'Submitted — waiting for HR to finish your onboarding',
  Active: 'Onboarding complete',
  Closed: 'Closed',
}

function Group({ title, rows }: Readonly<{ title: string; rows: readonly SummaryRow[] }>) {
  return (
    <PortalCard title={title} level={2} ariaLabel={title}>
      <SummaryRows rows={rows} />
    </PortalCard>
  )
}

/** AC-11.12: only the last digits are ever received; the rest is bullets so the screen cannot hold the full number. */
const masked = (bullets: number, last: string | null) => (last ? `${'•'.repeat(bullets)}${last}` : null)

/**
 * AC-11.11 / AC-11.12 / AC-11.14 / AC-11.15: a read-only, mobile-first view of what a finished candidate submitted.
 * There is deliberately no form control and no edit or submit button here; the only downloads are the candidate's own signed agreement (AC-14.9) and H&S acknowledgement (AC-16.13).
 */
export function PortalSummaryView({ token, summary: s, onBlock }: Readonly<{ token: string; summary: PortalSummary; onBlock: (block: PortalBlock) => void }>) {
  const visaStatus = isVisaStatus(s.workRightsStatus)
  return (
    <>
      <PortalCard title="Your submitted details">
        <p role="status" className="text-sm font-medium text-foreground">
          {statusText[s.status]}
        </p>
        <SummaryRows
          rows={[
            { label: 'Preferred name', value: s.fullName },
            { label: 'Job role', value: s.positionTitle },
            ...(s.submittedAt ? [{ label: 'Submitted', value: formatDateTime(s.submittedAt) }] : []),
          ]}
        />
        <p className="text-xs text-muted-foreground">These details are read-only. Contact HR if something needs to change.</p>
      </PortalCard>
      {s.hasSignedHsAcknowledgement && (
        <SuccessBanner title="Your onboarding is complete">
          {s.hasSignedAgreement && <SignedAgreementDownload token={token} onBlock={onBlock} />}
          <SignedAcknowledgementDownload token={token} onBlock={onBlock} />
        </SuccessBanner>
      )}
      {s.hasSignedAgreement && !s.hasSignedHsAcknowledgement && (
        <SuccessBanner title="Your agreement is signed">
          <SignedAgreementDownload token={token} onBlock={onBlock} />
        </SuccessBanner>
      )}
      <Group
        title="Your details"
        rows={[
          { label: 'Legal first name', value: s.legalFirstName },
          { label: 'Legal middle name', value: s.legalMiddleName },
          { label: 'Legal last name', value: s.legalLastName },
          { label: 'Date of birth', value: s.dateOfBirth ? formatDate(s.dateOfBirth) : null },
          { label: 'Address', value: s.address },
          { label: 'Mobile phone', value: s.phone },
          { label: 'Emergency contact name', value: s.emergencyContactName },
          { label: 'Emergency contact relationship', value: s.emergencyContactRelationship },
          { label: 'Emergency contact phone', value: s.emergencyContactPhone },
        ]}
      />
      <Group
        title="Right to work"
        rows={[
          { label: 'Status', value: s.workRightsStatus ? labelOf(workRightsOptions, s.workRightsStatus) : null },
          ...(visaStatus || s.visaExpiryDate ? [{ label: 'Visa expiry date', value: s.visaExpiryDate ? formatDate(s.visaExpiryDate) : null }] : []),
        ]}
      />
      <Group
        title="Tax and bank"
        rows={[
          { label: 'IRD number', value: masked(5, s.irdNumberLast3) },
          { label: 'Tax code', value: s.taxCode },
          { label: 'KiwiSaver', value: s.kiwiSaverStatus ? labelOf(kiwiSaverOptions, s.kiwiSaverStatus) : null },
          ...(s.kiwiSaverRate != null ? [{ label: 'KiwiSaver rate', value: `${Number(s.kiwiSaverRate)} %` }] : []),
          { label: 'Bank account', value: masked(4, s.bankAccountLast4) },
        ]}
      />
      <Group
        title="Health declarations"
        rows={healthQuestions.map(({ key, label }) => ({ label, value: s.health ? (s.health[key] ? 'Yes' : 'No') : null }))}
      />
      <PortalCard title="Documents" level={2} ariaLabel="Documents">
        {s.documents.length === 0 ? (
          <p className="text-sm text-muted-foreground">No documents uploaded.</p>
        ) : (
          <ul className="flex flex-col gap-2 text-sm">
            {s.documents.map((document, index) => (
              <li key={`${document.originalFileName}-${document.uploadedAt}-${index}`} className="flex flex-col gap-0.5">
                <span className="font-medium break-all text-foreground">{document.originalFileName}</span>
                <span className="text-xs text-muted-foreground">
                  {documentTypeLabelByCode(document.documentTypeCode)}, uploaded {formatDateTime(document.uploadedAt)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </PortalCard>
    </>
  )
}
