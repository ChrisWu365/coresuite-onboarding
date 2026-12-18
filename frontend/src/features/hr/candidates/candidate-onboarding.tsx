import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { RightToWorkGroup, TaxAndBankGroup } from '@/features/hr/shared/personal-groups'
import type { Shown } from '@/features/hr/shared/use-shown'
import { isWithheld } from '@/features/hr/shared/withheld'
import { CandidateHealthGroup } from './candidate-health-group'
import { CandidateIdentityGroup } from './candidate-identity-group'
import { showCandidatePersonal, type HealthDetail } from './candidate-show-api'
import type { CandidateDetail } from './candidates-api'

/**
 * AC-10.16: everything the candidate submitted, grouped like the wizard, with follow-ups and an expired visa highlighted.
 * AC-41.1 / AC-41.2: the server sends masked text; each group shows its full values only after its own Show. The health state belongs to the page (the alert reads it).
 */
export function CandidateOnboarding({ candidate: c, health }: Readonly<{ candidate: CandidateDetail; health: Shown<HealthDetail | null> }>) {
  const o = c.onboarding
  const personal = isWithheld(c.withheld, 'Personal')
  return (
    <Card>
      <CardHeader title="Onboarding details" actions={c.submittedAt && <span className="text-[13px] text-muted-foreground">Submitted {formatDateTime(c.submittedAt)}</span>} />
      <CardContent>
        <div className="flex flex-col gap-6">
          <CandidateIdentityGroup candidate={c} withheld={personal} />
          <RightToWorkGroup
            workRightsStatus={o.workRightsStatus}
            visaExpiryMasked={o.visaExpiryMasked}
            expired={o.visaExpired === true}
            withheld={personal}
            load={async () => (await showCandidatePersonal(c.id, 'RightToWork')).rightToWork}
          />
          <TaxAndBankGroup o={o} withheld={personal} load={async () => (await showCandidatePersonal(c.id, 'TaxAndBank')).taxAndBank} />
          <CandidateHealthGroup candidate={c} health={health} withheld={isWithheld(c.withheld, 'Health')} />
        </div>
      </CardContent>
    </Card>
  )
}
