import type { ReactNode } from 'react'
import type { components } from '@/api/schema'
import { Badge } from '@/components/ui/badge'
import { Field } from '@/components/ui/field'
import { formatDate } from './format-date-time'
import { maskAddress, maskDate, maskDigits } from './mask'
import { followUpPhrase, followUpQuestions, healthQuestions, kiwiSaverOptions, labelOf, workRightsOptions } from './onboarding-labels'
import { RevealToggle, useReveal } from './reveal-toggle'
import { isWithheld, NoAccess, type WithheldGroup } from './withheld'

type Schemas = components['schemas']

/** The flat personal fields plus the wizard's grouped answers: what both the portal form and the admin detail carry. */
export type OnboardingSource = Pick<
  Schemas['CandidateDetail'],
  'dateOfBirth' | 'phone' | 'address' | 'emergencyContactName' | 'emergencyContactPhone' | 'emergencyContactRelationship' | 'onboarding'
>

// "compact" is for a narrow side panel: one column, labels beside the values.
// `noAccess` replaces the whole group with the withheld note; `after` sits below the fields (a withheld part of an otherwise visible group).
function Group({ title, compact = false, action, noAccess = false, after, children }: Readonly<{ title: string; compact?: boolean; action?: ReactNode; noAccess?: boolean; after?: ReactNode; children?: ReactNode }>) {
  return (
    <section aria-label={title} className="flex flex-col gap-3">
      <div className="flex items-center justify-between gap-2">
        <h3 className="text-sm font-semibold text-foreground">{title}</h3>
        {action}
      </div>
      {noAccess ? <NoAccess /> : <dl className={compact ? 'flex flex-col' : 'grid gap-4 sm:grid-cols-2 lg:grid-cols-3'}>{children}</dl>}
      {after}
    </section>
  )
}

type Onboarding = OnboardingSource['onboarding']
type Withheld = readonly WithheldGroup[] | undefined

/**
 * The right-to-work fields, shown the same way on the candidate (AC-10.16) and, read-only, on the employee (AC-17.15a).
 * With `masked` (admin pages) the visa expiry date shows its year only until Show (AC-28.2).
 * With `withheld` (AC-31.13) the visa expiry date is replaced by the no-access note and there is no Show.
 */
export function RightToWorkGroup({
  workRightsStatus,
  visaExpiryDate,
  expired = false,
  compact = false,
  masked = false,
  withheld = false,
}: Readonly<{
  workRightsStatus: Onboarding['workRightsStatus']
  visaExpiryDate: Onboarding['visaExpiryDate']
  expired?: boolean
  compact?: boolean
  masked?: boolean
  withheld?: boolean
}>) {
  const layout = compact ? 'inline' : 'stacked'
  const reveal = useReveal()
  const hidden = masked && !reveal.shown
  const action = masked && !withheld && visaExpiryDate ? <RevealToggle what="right to work details" shown={reveal.shown} onToggle={reveal.toggle} /> : undefined
  return (
    <Group title="Right to work" compact={compact} action={action} after={withheld && <NoAccess label="Visa expiry date" />}>
      <Field label="Status" layout={layout}>{workRightsStatus ? labelOf(workRightsOptions, workRightsStatus) : null}</Field>
      {!withheld && (visaExpiryDate || workRightsStatus === 'WorkVisa' || workRightsStatus === 'StudentVisa') && (
        <Field label="Visa expiry date" layout={layout}>
          {visaExpiryDate && (
            <span className={expired ? 'font-medium text-danger' : undefined}>
              {hidden ? maskDate(visaExpiryDate) : formatDate(visaExpiryDate)}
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

/** With `masked` (admin pages) the IRD number keeps its last 3 digits and the bank account its last 4 until Show (AC-28.2). */
export function TaxAndBankGroup({ o, compact = false, masked = false, withheld = false }: Readonly<{ o: TaxAndBank; compact?: boolean; masked?: boolean; withheld?: boolean }>) {
  const layout = compact ? 'inline' : 'stacked'
  const reveal = useReveal()
  const hidden = masked && !reveal.shown
  const action = masked && !withheld && (o.irdNumber || o.bankAccount) ? <RevealToggle what="tax and bank details" shown={reveal.shown} onToggle={reveal.toggle} /> : undefined
  return (
    <Group title="Tax and bank" compact={compact} action={action} noAccess={withheld}>
      <Field label="IRD number" layout={layout}>{o.irdNumber && hidden ? maskDigits(o.irdNumber, 3) : o.irdNumber}</Field>
      <Field label="Tax code" layout={layout}>{o.taxCode}</Field>
      <Field label="KiwiSaver" layout={layout}>{o.kiwiSaverStatus ? labelOf(kiwiSaverOptions, o.kiwiSaverStatus) : null}</Field>
      {o.kiwiSaverRate != null && <Field label="KiwiSaver rate" layout={layout}>{`${Number(o.kiwiSaverRate)} %`}</Field>}
      <Field label="Bank account" layout={layout}>{o.bankAccount && hidden ? maskDigits(o.bankAccount, 4) : o.bankAccount}</Field>
    </Group>
  )
}

/** The reveal state of the health declarations (L3), owned by the page because the follow-up alert reads it too (AC-28.6). */
export type HealthReveal = Readonly<{ shown: boolean; onToggle: () => void }>

/** AC-28.3: what the hidden health group says instead of the answers. */
const healthStatusLine = (health: Onboarding['health']): string | null => {
  if (!health) return null
  const followUps = followUpQuestions(health).length
  return followUps === 0 ? 'Completed' : `Completed · ${followUps} ${followUpPhrase(followUps)} follow-up`
}

function HealthGroup({ o, highlight, compact, healthReveal, withheld }: Readonly<{ o: Onboarding; highlight: boolean; compact: boolean; healthReveal?: HealthReveal; withheld: boolean }>) {
  const layout = compact ? 'inline' : 'stacked'
  const hidden = healthReveal !== undefined && !healthReveal.shown
  const action = healthReveal && o.health && !withheld ? <RevealToggle what="health declarations" shown={healthReveal.shown} onToggle={healthReveal.onToggle} /> : undefined
  if (withheld) return <Group title="Health declarations" compact={compact} noAccess />
  if (hidden) {
    return (
      <Group title="Health declarations" compact={compact} action={action}>
        <Field label="Status" layout={layout}>{healthStatusLine(o.health)}</Field>
      </Group>
    )
  }
  return (
    <Group title="Health declarations" compact={compact} action={action}>
      {healthQuestions.map(({ key, label }) => {
        const answer = o.health?.[key]
        const flagged = highlight && answer?.needsFollowUp
        return (
          <Field key={key} label={label} layout={layout}>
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
  )
}

function IdentityGroup({ s, compact, masked, withheld }: Readonly<{ s: OnboardingSource; compact: boolean; masked: boolean; withheld: boolean }>) {
  const o = s.onboarding
  const layout = compact ? 'inline' : 'stacked'
  const reveal = useReveal()
  const hidden = masked && !reveal.shown
  const action = masked && !withheld && (s.dateOfBirth || s.address) ? <RevealToggle what="identity details" shown={reveal.shown} onToggle={reveal.toggle} /> : undefined
  return (
    <Group title="Identity" compact={compact} action={action} after={withheld && <NoAccess label="Date of birth and address" />}>
      <Field label="Legal first name" layout={layout}>{o.legalFirstName}</Field>
      <Field label="Legal middle name" layout={layout}>{o.legalMiddleName}</Field>
      <Field label="Legal last name" layout={layout}>{o.legalLastName}</Field>
      {!withheld && <Field label="Date of birth" layout={layout}>{s.dateOfBirth ? (hidden ? maskDate(s.dateOfBirth) : formatDate(s.dateOfBirth)) : null}</Field>}
      {!withheld && <Field label="Address" layout={layout}>{s.address && hidden ? maskAddress(s.address) : s.address}</Field>}
      <Field label="Mobile phone" layout={layout}>{s.phone}</Field>
      <Field label="Emergency contact name" layout={layout}>{s.emergencyContactName}</Field>
      <Field label="Emergency contact relationship" layout={layout}>{s.emergencyContactRelationship}</Field>
      <Field label="Emergency contact phone" layout={layout}>{s.emergencyContactPhone}</Field>
    </Group>
  )
}

/**
 * Everything the candidate entered, grouped like the wizard. With `highlight` (the admin view) the health answers
 * that need a follow-up and an expired visa stand out. With `masked` (the admin pages, slice 28) date of birth, address,
 * visa expiry, IRD number and bank account are partly masked until Show; passing `healthReveal` hides the health
 * declarations behind a status line until its own Show. The candidate's portal passes neither and sees its own entries in full.
 * `withheld` (AC-31.11, admin pages) lists the groups the server left out; each shows the no-access note instead of its values.
 */
export function OnboardingSummary({
  source: s,
  highlight = false,
  compact = false,
  masked = false,
  healthReveal,
  withheld,
}: Readonly<{ source: OnboardingSource; highlight?: boolean; compact?: boolean; masked?: boolean; healthReveal?: HealthReveal; withheld?: Withheld }>) {
  const o = s.onboarding
  const expired = highlight && o.visaExpired === true
  const personal = isWithheld(withheld, 'Personal')
  return (
    <div className="flex flex-col gap-6">
      <IdentityGroup s={s} compact={compact} masked={masked} withheld={personal} />
      <RightToWorkGroup workRightsStatus={o.workRightsStatus} visaExpiryDate={o.visaExpiryDate} expired={expired} compact={compact} masked={masked} withheld={personal} />
      <TaxAndBankGroup o={o} compact={compact} masked={masked} withheld={personal} />
      <HealthGroup o={o} highlight={highlight} compact={compact} healthReveal={healthReveal} withheld={isWithheld(withheld, 'Health')} />
    </div>
  )
}
