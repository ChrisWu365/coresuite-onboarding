import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import type { DashboardOverview } from './dashboard-api'

vi.mock('@/auth/userManager')

const candidateId = '33333333-3333-4333-8333-333333333333'
const employeeId = '55555555-5555-4555-8555-555555555555'
const siteId = '11111111-1111-4111-8111-111111111111'

const emptyOverview: DashboardOverview = {
  workforce: { active: 0, activeSites: 0, onboarding: 0, onboardingFirstStart: null, onboardingLastStart: null, offboarding: 0, nextOffboardingName: null, nextOffboardingDate: null, notAssigned: 0 },
  onboarding: [],
  compliance: [],
  sites: [],
  unassigned: [],
}

type Reply = { status: number; body?: unknown }

/** Serves the dashboard endpoints (defaults: empty); returns the paths called, in order. */
function serve(replies: { overview?: Reply; activity?: Reply } = {}) {
  const calls: string[] = []
  mockApi((_method, url) => {
    calls.push(url.pathname)
    if (url.pathname.endsWith('/overview')) return replies.overview ?? { status: 200, body: emptyOverview }
    if (url.pathname.endsWith('/activity')) return replies.activity ?? { status: 200, body: [] }
    if (url.pathname.endsWith('/attention-counts')) return { status: 200, body: { candidatesNeedingYou: 0, failedEmails: 0 } }
    return { status: 404 }
  })
  return calls
}

const region = async (name: string) => within(await screen.findByRole('region', { name }))
const hours = (h: number) => new Date(Date.now() - h * 3_600_000).toISOString()

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('workforce row', () => {
  const workforce = { active: 16, activeSites: 4, onboarding: 3, onboardingFirstStart: '2026-12-15', onboardingLastStart: '2026-12-16', offboarding: 1, nextOffboardingName: 'Mere Tipene', nextOffboardingDate: '2026-12-19', notAssigned: 2 }

  const tiles = async () => (await region('Workforce')).getAllByRole('link').filter((link) => link.textContent !== 'All employees').map((link) => link.textContent)

  it('AC-23.1 shows the four tiles with their sub-lines', async () => {
    serve({ overview: { status: 200, body: { ...emptyOverview, workforce } } })
    renderApp('/app')

    expect(await tiles()).toEqual(['Active16Across 4 sites', 'Onboarding3Start 15–16 Dec', 'Offboarding1Mere Tipene · last day 19 Dec', 'Not assigned to a site2Needs a site'])
  })

  it('AC-23.1 says None and "Everyone has a site" at zero', async () => {
    serve({ overview: { status: 200, body: { ...emptyOverview, workforce: { ...workforce, onboarding: 0, offboarding: 0, notAssigned: 0, activeSites: 1 } } } })
    renderApp('/app')

    expect(await tiles()).toEqual(['Active16Across 1 site', 'Onboarding0None', 'Offboarding0None', 'Not assigned to a site0Everyone has a site'])
  })

  it('AC-23.2 links each tile to the list where those people are', async () => {
    serve({ overview: { status: 200, body: { ...emptyOverview, workforce } } })
    renderApp('/app')

    const row = await region('Workforce')
    const href = (name: RegExp) => row.getByRole('link', { name }).getAttribute('href')
    expect(href(/^Active/)).toBe('/app/employees?status=Active')
    expect(href(/^Onboarding/)).toBe('/app/candidates')
    expect(href(/^Offboarding/)).toBe('/app/employees?status=OffboardingInProgress')
    expect(href(/^Not assigned/)).toBe('/app/employees?status=Active&site=none')
  })
})

describe('task lists', () => {
  const onboarding = [
    { kind: 'LinkExpired', overdue: true, count: 1, names: ['Tama Rewi'], subjectId: candidateId, since: new Date(Date.now() - 2 * 86_400_000).toISOString(), detail: null },
    { kind: 'ToReview', overdue: false, count: 5, names: ['Jack O’Brien', 'Ella Hart', 'Kiri Moana'], subjectId: null, since: new Date(Date.now() - 4 * 86_400_000).toISOString(), detail: null },
    { kind: 'ReadyToActivate', overdue: false, count: 2, names: ['Zoe Clarke', 'Leo Fraser'], subjectId: null, since: null, detail: null },
  ]
  const compliance = [
    { kind: 'VisaExpired', overdue: true, count: 1, names: ['Sam Patel'], subjectId: employeeId, since: null, detail: null },
    { kind: 'EmailFailed', overdue: true, count: 2, names: ['Daniel Kim', 'Ana Lemalu'], subjectId: null, since: null, detail: 'HsLink' },
    { kind: 'ContractsAwaitingSignature', overdue: false, count: 1, names: ['Priya Sharma'], subjectId: employeeId, since: new Date(Date.now() - 6 * 86_400_000).toISOString(), detail: null },
    { kind: 'HsOutstanding', overdue: false, count: 4, names: ['Aroha Ngata'], subjectId: null, since: null, detail: 'Site induction v3' },
  ]

  it('AC-23.3 AC-23.5 AC-23.6 shows each onboarding item with its count, names, note, tag and link, in the order received', async () => {
    serve({ overview: { status: 200, body: { ...emptyOverview, onboarding } } })
    renderApp('/app')

    const list = await region('Onboarding')
    const items = list.getAllByRole('link')
    expect(items.map((item) => item.getAttribute('href'))).toEqual([`/app/candidates/${candidateId}`, '/app/candidates?status=PendingReview', '/app/candidates?status=ReadyForActivation'])
    expect(items[0]!.textContent).toBe('1Onboarding link expiredTama Rewi · expired 2 days agoOverdue')
    expect(items[1]!.textContent).toBe('5Candidates to reviewJack O’Brien, Ella Hart, Kiri Moana and 2 more · oldest 4 days')
    expect(items[2]!.textContent).toBe('2Ready to activateZoe Clarke, Leo Fraser')
    expect(list.getByText('8 open')).toBeTruthy()
    expect(list.getAllByText('Overdue')).toHaveLength(1)
  })

  it('AC-23.4 shows each compliance item and links it', async () => {
    serve({ overview: { status: 200, body: { ...emptyOverview, compliance } } })
    renderApp('/app')

    const list = await region('Contracts & compliance')
    const items = list.getAllByRole('link')
    expect(items.map((item) => item.getAttribute('href'))).toEqual([`/app/employees/${employeeId}`, '/app/email-outbox?status=Failed', `/app/employees/${employeeId}`, '/app/employees?task=hs-outstanding'])
    expect(items[0]!.textContent).toContain('Sam Patel')
    expect(items[0]!.textContent).not.toContain('expired 2 Dec 2026') // AC-41.7
    expect(items[1]!.textContent).toContain('Daniel Kim, Ana Lemalu · H&S link')
    expect(items[2]!.textContent).toContain('Priya Sharma · sent 6 days ago')
    expect(items[3]!.textContent).toContain('Aroha Ngata and 3 more · Site induction v3')
    expect(list.getByText('8 open')).toBeTruthy()
  })

  it('AC-23.3 AC-23.4 link several expired links or visas to the lists, not to one record', async () => {
    const many = [{ ...onboarding[0]!, count: 3, subjectId: null }]
    const visas = [{ ...compliance[0]!, count: 2, subjectId: null, detail: null }]
    serve({ overview: { status: 200, body: { ...emptyOverview, onboarding: many, compliance: visas } } })
    renderApp('/app')

    expect((await (await region('Onboarding')).findByRole('link')).getAttribute('href')).toBe('/app/candidates?task=link-expired')
    expect((await region('Contracts & compliance')).getByRole('link').getAttribute('href')).toBe('/app/employees?task=visa-expired')
  })

  it('AC-23.7 shows "Nothing to do here" in an empty list and no "N open"', async () => {
    serve()
    renderApp('/app')

    for (const name of ['Onboarding', 'Contracts & compliance']) {
      const list = await region(name)
      expect(list.getByText('Nothing to do here')).toBeTruthy()
      expect(list.queryByText(/open$/)).toBeNull()
    }
  })
})

describe('site allocation', () => {
  it('AC-23.8 lists sites with their headcount, the unassigned people by name and a link to Sites', async () => {
    serve({
      overview: {
        status: 200,
        body: {
          ...emptyOverview,
          sites: [{ siteId, siteName: 'Penrose', headcount: 6 }, { siteId: 'x', siteName: 'Head office', headcount: 0 }],
          unassigned: [{ id: 'a', fullName: 'Daniel Kim' }, { id: 'b', fullName: 'Ana Lemalu' }, { id: 'c', fullName: 'Lucas Nguyen' }, { id: 'd', fullName: 'Fourth One' }],
        },
      },
    })
    renderApp('/app')

    const card = await region('Site allocation')
    expect(card.getByRole('link', { name: 'Penrose' }).getAttribute('href')).toBe(`/app/sites/${siteId}`)
    expect(card.getByRole('link', { name: 'Sites' }).getAttribute('href')).toBe('/app/sites')
    const rows = card.getAllByRole('listitem').map((row) => row.textContent)
    expect(rows).toEqual(['Penrose6', 'Head office0', 'Not assignedDaniel Kim, Ana Lemalu, Lucas Nguyen and 1 more4'])
  })

  it('AC-23.13 shows the sites empty state', async () => {
    serve()
    renderApp('/app')

    expect((await region('Site allocation')).getByText('No active sites')).toBeTruthy()
  })
})

describe('recent activity', () => {
  it('AC-23.9 shows sentences with names and relative times, and the fallback for an unknown action', async () => {
    serve({
      activity: {
        status: 200,
        body: [
          { occurredAt: hours(2), actor: 'candidate', action: 'Submitted', entityType: 'Candidate', entityId: candidateId, subjectName: 'Priya Sharma' },
          { occurredAt: hours(30), actor: 'admin@example.com', action: 'SomethingNew', entityType: 'Employee', entityId: employeeId, subjectName: 'Liam Chen' },
          { occurredAt: hours(3), actor: 'admin@example.com', action: 'ContractCreated', entityType: 'Contract', entityId: employeeId, subjectName: 'Maya Patel' },
          { occurredAt: hours(4), actor: 'admin@example.com', action: 'ContractCreated', entityType: 'Contract', entityId: employeeId, subjectName: null },
        ],
      },
    })
    renderApp('/app')

    const feed = await region('Recent activity')
    const rows = (await feed.findAllByRole('listitem')).map((row) => row.textContent)
    expect(rows).toEqual([
      'PSPriya Sharma submitted onboarding details2h',
      'LCLiam Chen: SomethingNew1d',
      'MPMaya Patel had a contract created3h',
      'Aadmin@example.com: Contract created4h',
    ])
    expect(feed.queryByText('View all')).toBeNull()
  })

  it('AC-23.13 shows "No activity yet"', async () => {
    serve()
    renderApp('/app')

    expect(await (await region('Recent activity')).findByText('No activity yet')).toBeTruthy()
  })

  it('shows its own error with Retry without blanking the overview', async () => {
    const calls = serve({ activity: { status: 500 } })
    renderApp('/app')

    const feed = await region('Recent activity')
    expect(await feed.findByText('Could not load recent activity.')).toBeTruthy()
    expect(await region('Workforce')).toBeTruthy()
    const before = calls.filter((path) => path.endsWith('/overview')).length

    fireEvent.click(feed.getByRole('button', { name: 'Retry' }))
    await vi.waitFor(() => expect(calls.filter((path) => path.endsWith('/activity')).length).toBeGreaterThan(1))
    expect(calls.filter((path) => path.endsWith('/overview')).length).toBe(before)
  })
})

describe('dashboard errors', () => {
  it('AC-23.11 shows the shared load error with Retry, and recovers', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname.endsWith('/overview')) return failing ? { status: 500 } : { status: 200, body: emptyOverview }
      // The set-up checklist has its own Retry (AC-48.5); here it has nothing to show.
      if (url.pathname.endsWith('/setup')) return { status: 200, body: { contractTemplate: true, mandatoryHsDocument: true, site: true, firstCandidate: true } }
      return url.pathname.endsWith('/activity') ? { status: 200, body: [] } : { status: 500 }
    })
    renderApp('/app')

    expect(await screen.findByText('Could not load the dashboard.')).toBeTruthy()
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('region', { name: 'Workforce' })).toBeTruthy()
  })

  it('AC-23.13 shows zero tiles and the empty lists when there is nothing', async () => {
    serve()
    renderApp('/app')

    const row = await region('Workforce')
    expect(row.getAllByRole('link').filter((link) => /^(Active|Onboarding|Offboarding|Not assigned)/.test(link.textContent ?? '')).every((link) => /0/.test(link.textContent ?? ''))).toBe(true)
    expect((await region('Onboarding')).getByText('Nothing to do here')).toBeTruthy()
  })
})
