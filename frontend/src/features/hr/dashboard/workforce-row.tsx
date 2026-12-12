import { Link } from '@tanstack/react-router'
import type { ReactNode } from 'react'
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

/** The four headline counts; each tile opens the list where those people are (AC-23.2). */
export function WorkforceRow({ workforce }: Readonly<{ workforce: WorkforceSummary }>) {
  const active = Number(workforce.active)
  const sites = Number(workforce.activeSites)
  const onboarding = Number(workforce.onboarding)
  const offboarding = Number(workforce.offboarding)
  const notAssigned = Number(workforce.notAssigned)
  const first = workforce.onboardingFirstStart

  return (
    <Card aria-label="Workforce">
      <CardHeader title="Workforce" actions={<Link to="/employees" className="text-sm font-medium text-accent hover:underline">All employees</Link>} />
      <div className="grid sm:grid-cols-2 lg:grid-cols-4">
        <Link to="/employees" search={{ status: 'Active' }} className={tileClass}>
          <Tile label="Active" value={active}>Across {sites} {sites === 1 ? 'site' : 'sites'}</Tile>
        </Link>
        <Link to="/candidates" className={tileClass}>
          <Tile label="Onboarding" value={onboarding}>{onboarding > 0 && first ? startRange(first, workforce.onboardingLastStart) : 'None'}</Tile>
        </Link>
        <Link to="/employees" search={{ status: 'OffboardingInProgress' }} className={tileClass}>
          <Tile label="Offboarding" value={offboarding}>
            {offboarding > 0 && workforce.nextOffboardingName && workforce.nextOffboardingDate
              ? `${workforce.nextOffboardingName} · last day ${shortDay(workforce.nextOffboardingDate)}`
              : 'None'}
          </Tile>
        </Link>
        <Link to="/employees" search={{ site: notAssignedSite }} className={tileClass}>
          <Tile label="Not assigned to a site" value={notAssigned}>
            {notAssigned > 0 ? <span className="font-medium text-warning">Needs a site</span> : 'Everyone has a site'}
          </Tile>
        </Link>
      </div>
    </Card>
  )
}
