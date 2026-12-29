import type { ReactNode } from 'react'
import { Badge } from '@/components/ui/badge'
import { Field } from '@/components/ui/field'
import type { components } from '@/api/schema'
import { DetailGroup } from './detail-group'
import { formatDate } from './format-date-time'
import { kiwiSaverOptions, labelOf, workRightsOptions } from './onboarding-labels'
import { useShown } from './use-shown'
import { isVisaStatus } from './visa-date'
import { NoAccess } from './withheld'

type Schemas = components['schemas']

/**
 * The right-to-work fields, shown the same way on the candidate (AC-10.16) and, read-only, on the employee (AC-17.15a).
 * The visa expiry shows its year only until Show (AC-28.2); `load` fetches the full date (AC-41.2). With `withheld` (AC-31.13)
 * the visa expiry date is replaced by the no-access note and there is no Show.
 */
export function RightToWorkGroup({
  workRightsStatus,
  visaExpiryMasked,
  expired = false,
  expiresSoon = false,
  missingStatus,
  action,
  note,
  compact = false,
  withheld = false,
  load,
}: Readonly<{
  workRightsStatus: Schemas['WorkRightsStatus'] | null
  visaExpiryMasked: string | null
  expired?: boolean
  expiresSoon?: boolean
  /** What a status that was never recorded reads as, instead of "Not provided". */
  missingStatus?: string
  action?: ReactNode
  /** A sentence under the fields. */
  note?: string
  compact?: boolean
  withheld?: boolean
  load: () => Promise<Schemas['RightToWorkValues'] | null>
}>) {
  const layout = compact ? 'inline' : 'stacked'
  const shown = useShown(load)
  const visa = shown.values?.visaExpiryDate ? formatDate(shown.values.visaExpiryDate) : visaExpiryMasked
  return (
    <DetailGroup
      title="Right to work"
      compact={compact}
      what="right to work details"
      show={visaExpiryMasked && !withheld ? shown : undefined}
      action={action}
      after={
        <>
          {withheld && <NoAccess label="Visa expiry date" />}
          {note && <p className="text-[13px] text-muted-foreground">{note}</p>}
        </>
      }
    >
      <Field label="Status" layout={layout}>{workRightsStatus ? labelOf(workRightsOptions, workRightsStatus) : missingStatus}</Field>
      {!withheld && (visaExpiryMasked || isVisaStatus(workRightsStatus)) && (
        <Field label="Visa expiry date" layout={layout}>
          {visa && (
            <span className={expired ? 'font-medium text-danger' : undefined}>
              {visa}
              {expired && (
                <Badge tone="danger" className="ml-2">
                  Expired
                </Badge>
              )}
              {expiresSoon && (
                <Badge tone="warning" className="ml-2">
                  Expires soon
                </Badge>
              )}
            </span>
          )}
        </Field>
      )}
    </DetailGroup>
  )
}

type Masked = Readonly<Pick<Schemas['EmployeePayrollResponse'], 'irdNumberMasked' | 'taxCodeProvided' | 'kiwiSaverProvided' | 'bankAccountMasked'>>
const HIDDEN = '•••'

/**
 * Tax and bank: the server's masked text (IRD number keeps its last 3 digits, the bank account its last 4) until Show; tax code and KiwiSaver
 * are only "provided" until Show (AC-41.3). `load` fetches the full values.
 */
export function TaxAndBankGroup({
  o,
  compact = false,
  withheld = false,
  badge,
  emptyNote,
  load,
}: Readonly<{ o: Masked; compact?: boolean; withheld?: boolean; badge?: ReactNode; emptyNote?: string; load: () => Promise<Schemas['TaxAndBankValues'] | null> }>) {
  const layout = compact ? 'inline' : 'stacked'
  const shown = useShown(load)
  const v = shown.values
  const anything = o.irdNumberMasked || o.bankAccountMasked || o.taxCodeProvided || o.kiwiSaverProvided
  const kiwi = v ? (v.kiwiSaverStatus ? labelOf(kiwiSaverOptions, v.kiwiSaverStatus) : null) : o.kiwiSaverProvided ? HIDDEN : null
  return (
    <DetailGroup title="Tax and bank" compact={compact} what="tax and bank details" show={anything ? shown : undefined} noAccess={withheld} badge={badge} empty={anything ? undefined : emptyNote}>
      <Field label="IRD number" layout={layout}>{v ? v.irdNumber : o.irdNumberMasked}</Field>
      <Field label="Tax code" layout={layout}>{v ? v.taxCode : o.taxCodeProvided ? HIDDEN : null}</Field>
      <Field label="KiwiSaver" layout={layout}>{kiwi}</Field>
      {v?.kiwiSaverRate != null && <Field label="KiwiSaver rate" layout={layout}>{`${Number(v.kiwiSaverRate)} %`}</Field>}
      <Field label="Bank account" layout={layout}>{v ? v.bankAccount : o.bankAccountMasked}</Field>
    </DetailGroup>
  )
}
