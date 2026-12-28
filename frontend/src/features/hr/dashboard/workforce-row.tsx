import { Link } from '@tanstack/react-router'
import type { ReactNode } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Card, CardHeader } from '@/components/ui/card'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import type { WorkforceSummary } from './dashboard-api'
import { shortDay, startRange } from './dashboard-format'

const tileClass = 'flex flex-col gap-1 border-border px-5 py-4 hover:bg-subtle sm:border-r sm:last:border-r-0'

function Tile({ label, value, children }: Readonly<{ label: string; value: number; children: ReactNode }>) {
  return (
    <>
      <span className="text-[13px] font-medium text-body">{label}</span>
      <span className="text-[28px] leading-8 font-semibold tracking-[-0.02em] text-foreground tabular-nums">{value}</span>
      <span className="text-[13px] text-muted-foreground">{children}</span>
    </>
  )
}

/**
 * The four headline counts; each tile opens the list where those people are (AC-23.2). AC-31.10: a count the server sent as
 * `null` belongs to an area the member cannot read, so its tile is not drawn (never as 0); with no count left there is no card.
 */
export function WorkforceRow({ workforce }: Readonly<{ workforce: WorkforceSummary }>) {
  const canOpenEmployees = useCan('employees.read')
  const { active, activeSites, onboarding, offboarding, notAssigned } = workforce
  const first = workforce.onboardingFirstStart
  if (active == null && onboarding == null && offboarding == null && notAssigned == null) return null

  return (
    <Card aria-label="Workforce">
      <CardHeader
        title="Workforce"
        actions={canOpenEmployees && <Link to="/app/employees" className="text-sm font-medium text-accent hover:underline">All employees</Link>}
      />
      <div className="grid sm:grid-cols-2 lg:grid-cols-4">
        {active != null && (
          <Link to="/app/employees" search={{ status: 'Active' }} className={tileClass}>
            <Tile label="Active" value={Number(active)}>{activeSites == null ? '' : `Across ${Number(activeSites)} ${Number(activeSites) === 1 ? 'site' : 'sites'}`}</Tile>
          </Link>
        )}
        {onboarding != null && (
          <Link to="/app/candidates" className={tileClass}>
            <Tile label="Onboarding" value={Number(onboarding)}>{Number(onboarding) > 0 && first ? startRange(first, workforce.onboardingLastStart) : 'None'}</Tile>
          </Link>
        )}
        {offboarding != null && (
          <Link to="/app/employees" search={{ status: 'OffboardingInProgress' }} className={tileClass}>
            <Tile label="Offboarding" value={Number(offboarding)}>
              {Number(offboarding) > 0 && workforce.nextOffboardingName && workforce.nextOffboardingDate
                ? `${workforce.nextOffboardingName} · last day ${shortDay(workforce.nextOffboardingDate)}`
                : 'None'}
            </Tile>
          </Link>
        )}
        {notAssigned != null && (
          <Link to="/app/employees" search={{ status: 'Active', site: notAssignedSite }} className={tileClass}>
            <Tile label="Not assigned to a site" value={Number(notAssigned)}>
              {Number(notAssigned) > 0 ? <span className="font-medium text-warning">Needs a site</span> : 'Everyone has a site'}
            </Tile>
          </Link>
        )}
      </div>
    </Card>
  )
}
