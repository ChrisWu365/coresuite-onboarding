import type { ReactNode } from 'react'
import { Alert } from '@/components/ui/alert'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { PortalCard } from '@/features/hr/shared/portal-states'
import type { PortalForm } from './portal-api'
import { SummaryRows } from './summary-rows'

/**
 * The wizard's intro card (AC-25.3): the labelled rows HR set (the candidate's legal name is asked in step 1), the link
 * expiry and, as `children`, the step indicator. HR's change request shows right below it as a warning.
 */
export function PortalIntro({ form, children }: Readonly<{ form: PortalForm; children: ReactNode }>) {
  return (
    <>
      <PortalCard title="Complete your details">
        <SummaryRows
          rows={[
            { label: 'Preferred name', value: form.fullName },
            { label: 'Job role', value: form.positionTitle },
          ]}
        />
        <p className="text-[13px] text-muted-foreground">This link expires {formatDateTime(form.tokenExpiresAt)}.</p>
        {children}
      </PortalCard>
      {form.reviewNote && (
        <Alert role="note" tone="warning" title="HR asked for changes:">
          {form.reviewNote}
        </Alert>
      )}
    </>
  )
}
