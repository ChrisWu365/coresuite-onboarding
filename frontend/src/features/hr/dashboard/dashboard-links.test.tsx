import { cleanup, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import type { DashboardTask, DashboardTaskKind } from './dashboard-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const person = '55555555-5555-4555-8555-555555555555'
const task = (kind: DashboardTaskKind, count: number): DashboardTask => ({ kind, count, names: ['Sam'], since: null, detail: null, overdue: false, subjectId: count === 1 && kind !== 'EmailFailed' ? person : null })

function serve(tasks: DashboardTask[]) {
  mockApi((_method, url) => {
    if (!url.pathname.endsWith('/overview')) return { status: 200, body: [] }
    const workforce = { active: 0, activeSites: 0, onboarding: 1, onboardingFirstStart: null, onboardingLastStart: null, offboarding: 0, nextOffboardingName: null, nextOffboardingDate: null, notAssigned: 0 }
    return { status: 200, body: { workforce, onboarding: [], compliance: tasks, sites: [], unassigned: [] } }
  })
}

const compliance = async () => within(await screen.findByRole('region', { name: 'Contracts & compliance' }))

const cases: [DashboardTaskKind, string, string][] = [
  ['LinkExpired', `/app/candidates/${person}`, '/app/candidates?task=link-expired'],
  ['ToReview', `/app/candidates/${person}`, '/app/candidates?status=PendingReview'],
  ['ReadyToActivate', `/app/candidates/${person}`, '/app/candidates?status=ReadyForActivation'],
  ['VisaExpired', `/app/employees/${person}`, '/app/employees?task=visa-expired'],
  ['VisaExpiresSoon', `/app/employees/${person}`, '/app/employees?task=visa-expires-soon'],
  ['RightToWorkMissing', `/app/employees/${person}`, '/app/employees?task=right-to-work-missing'],
  ['LastDayPassed', `/app/employees/${person}`, '/app/employees?task=last-day-passed'],
  ['ContractsAwaitingSignature', `/app/employees/${person}`, '/app/employees?task=contract-unsigned'],
  ['HsOutstanding', `/app/employees/${person}`, '/app/employees?task=hs-outstanding'],
  ['HsMissing', `/app/employees/${person}`, '/app/employees?task=hs-missing'],
  ['EmailFailed', '/app/email-outbox?status=Failed', '/app/email-outbox?status=Failed'],
]

describe('dashboard links', () => {
  it.each(cases)('AC-47.4 AC-47.5 AC-47.9 %s opens the person for one and the filtered list for more', async (kind, one, many) => {
    serve([task(kind, 1)])
    renderApp('/app')
    expect((await compliance()).getByRole('link').getAttribute('href')).toBe(one)
    cleanup()

    serve([task(kind, 3)])
    renderApp('/app')
    expect((await compliance()).getByRole('link').getAttribute('href')).toBe(many)
  })

  it.each([
    ['ToReview', 1, ['employees.read']],
    ['VisaExpired', 2, ['employees.read']],
    ['VisaExpiresSoon', 2, ['employees.read']],
    ['ContractsAwaitingSignature', 2, ['employees.read']],
    ['HsOutstanding', 2, ['employees.read']],
    ['HsMissing', 2, ['employees.read']],
    ['LastDayPassed', 1, ['candidates.read']],
    ['EmailFailed', 1, ['employees.read']],
  ] as [DashboardTaskKind, number, PermissionKey[]][])('AC-47.10 %s (%s) has no link when the member cannot open its target', async (kind, count, permissions) => {
    signInAs('Member', permissions)
    serve([task(kind, count)])
    renderApp('/app')
    const list = await compliance()
    expect(list.getByRole('listitem').textContent).toContain('Sam')
    expect(list.queryByRole('link')).toBeNull()
  })

  it('AC-47.8 the tiles open lists, also for one', async () => {
    serve([])
    renderApp('/app')
    const tiles = within(await screen.findByRole('region', { name: 'Workforce' }))
    expect(tiles.getByRole('link', { name: /^Onboarding/ }).getAttribute('href')).toBe('/app/candidates')
    expect(tiles.getByRole('link', { name: /^Active/ }).getAttribute('href')).toBe('/app/employees?status=Active')
    expect(tiles.getByRole('link', { name: /^Offboarding/ }).getAttribute('href')).toBe('/app/employees?status=OffboardingInProgress')
    expect(tiles.getByRole('link', { name: /^Not assigned/ }).getAttribute('href')).toBe('/app/employees?status=Active&site=none')
  })
})
