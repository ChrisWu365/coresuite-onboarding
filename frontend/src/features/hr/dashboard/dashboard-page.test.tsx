import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

const ada = '33333333-3333-4333-8333-333333333333'
const grace = '44444444-4444-4444-8444-444444444444'
const siteId = '11111111-1111-4111-8111-111111111111'
const employeeId = '55555555-5555-4555-8555-555555555555'

type Reply = { status: number; body?: unknown }
type Replies = Partial<Record<'review-queue' | 'onboarding' | 'site-headcount' | 'activity', Reply>>

const empty: Required<Replies> = {
  'review-queue': { status: 200, body: { count: 0, items: [] } },
  onboarding: { status: 200, body: [] },
  'site-headcount': { status: 200, body: [] },
  activity: { status: 200, body: [] },
}

/** Serves the four dashboard endpoints (defaults: empty); returns the paths called, in order. */
function serve(replies: Replies = {}) {
  const calls: string[] = []
  mockApi((_method, url) => {
    calls.push(url.pathname)
    const name = url.pathname.replace('/api/admin/dashboard/', '') as keyof Replies
    return replies[name] ?? empty[name] ?? { status: 404 }
  })
  return calls
}

const panel = async (name: string) => within(await screen.findByRole('region', { name }))

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('review queue panel', () => {
  it('AC-06.13: shows the count and links each candidate', async () => {
    serve({
      'review-queue': {
        status: 200,
        body: {
          count: 2,
          items: [
            { id: ada, fullName: 'Ada Lovelace', status: 'Submitted' },
            { id: grace, fullName: 'Grace Hopper', status: 'PendingReview' },
          ],
        },
      },
    })
    renderApp('/')

    const queue = (await panel('Review queue'))
    expect((await queue.findByLabelText('Candidates awaiting review')).textContent).toBe('2')
    expect(queue.getByRole('link', { name: 'Ada Lovelace' }).getAttribute('href')).toBe(`/candidates/${ada}`)
    expect(queue.getByRole('link', { name: 'Grace Hopper' }).getAttribute('href')).toBe(`/candidates/${grace}`)
  })

  it('AC-06.13: says so when no candidate awaits review', async () => {
    serve()
    renderApp('/')

    expect(await (await panel('Review queue')).findByText('No candidates awaiting review.')).toBeTruthy()
  })
})

describe('onboarding panel', () => {
  it('AC-06.14: lists each employee with badges for the missing items', async () => {
    serve({
      onboarding: {
        status: 200,
        body: [
          { id: employeeId, fullName: 'Ada Lovelace', latestContractStatus: 'Sent', hsPendingCount: 2, activeSiteCount: 0, readyToActivate: false },
          { id: grace, fullName: 'Grace Hopper', latestContractStatus: null, hsPendingCount: 0, activeSiteCount: 1, readyToActivate: false },
        ],
      },
    })
    renderApp('/')

    const onboarding = (await panel('Onboarding'))
    expect((await onboarding.findByRole('link', { name: 'Ada Lovelace' })).getAttribute('href')).toBe(`/employees/${employeeId}`)
    expect(onboarding.getByText('Contract: Sent')).toBeTruthy()
    expect(onboarding.getByText('H&S: 2 Pending')).toBeTruthy()
    expect(onboarding.getByText('Sites: 0')).toBeTruthy()
    expect(onboarding.getByText('Contract: None')).toBeTruthy()
    expect(onboarding.queryByText('Ready to activate')).toBeNull()
  })

  it('AC-06.14: marks a fully ready employee "Ready to activate"', async () => {
    serve({
      onboarding: {
        status: 200,
        body: [{ id: employeeId, fullName: 'Ada Lovelace', latestContractStatus: 'Signed', hsPendingCount: 0, activeSiteCount: 1, readyToActivate: true }],
      },
    })
    renderApp('/')

    expect(await (await panel('Onboarding')).findByText('Ready to activate')).toBeTruthy()
  })

  it('AC-06.14: shows an empty state', async () => {
    serve()
    renderApp('/')

    expect(await (await panel('Onboarding')).findByText('No employees are onboarding.')).toBeTruthy()
  })
})

describe('site headcount panel', () => {
  it('AC-06.15: shows the headcount per site, including 0', async () => {
    serve({
      'site-headcount': {
        status: 200,
        body: [
          { siteId, siteName: 'Auckland Depot', headcount: 3 },
          { siteId: grace, siteName: 'Empty Yard', headcount: 0 },
        ],
      },
    })
    renderApp('/')

    const headcount = (await panel('Site headcount'))
    const depot = (await headcount.findByRole('link', { name: 'Auckland Depot' })).closest('li')!
    expect(within(depot).getByText('3')).toBeTruthy()
    expect(within(headcount.getByRole('link', { name: 'Empty Yard' }).closest('li')!).getByText('0')).toBeTruthy()
  })

  it('AC-06.15: shows an empty state without active sites', async () => {
    serve()
    renderApp('/')

    expect(await (await panel('Site headcount')).findByText('No active sites.')).toBeTruthy()
  })
})

describe('activity panel', () => {
  it('AC-06.16: shows actor, action and NZ time in the server order, and no entity id', async () => {
    serve({
      activity: {
        status: 200,
        body: [
          { occurredAt: '2026-12-03T23:30:00Z', actor: 'admin@example.com', action: 'EmployeeActivated', entityType: 'Employee', entityId: employeeId },
          { occurredAt: '2026-12-01T00:00:00Z', actor: 'system', action: 'CandidateCreated', entityType: 'Candidate', entityId: ada },
        ],
      },
    })
    renderApp('/')

    const activity = (await panel('Recent activity'))
    await activity.findByText('EmployeeActivated', { exact: false })
    const rows = activity.getAllByRole('listitem').map((row) => row.textContent)
    expect(rows[0]).toMatch(/^admin@example\.com EmployeeActivated4 Dec 2026, 12:30\spm$/)
    expect(rows[1]).toContain('CandidateCreated')
    expect(activity.queryByText(employeeId, { exact: false })).toBeNull()
  })

  it('AC-06.16: shows an empty state', async () => {
    serve()
    renderApp('/')

    expect(await (await panel('Recent activity')).findByText('No recent activity.')).toBeTruthy()
  })
})

describe('panel states', () => {
  it('AC-06.17: each panel shows Loading until its own data arrives', async () => {
    vi.mocked(fetch).mockImplementation(() => new Promise(() => {}))
    renderApp('/')

    for (const name of ['Review queue', 'Onboarding', 'Site headcount', 'Recent activity']) {
      expect((await screen.findByRole('region', { name })).textContent).toContain('Loading…')
    }
  })

  it('AC-06.17: a failing panel shows an error and Retry while the others stay filled', async () => {
    serve({ onboarding: { status: 500 }, 'site-headcount': { status: 200, body: [{ siteId, siteName: 'Auckland Depot', headcount: 1 }] } })
    renderApp('/')

    const onboarding = (await panel('Onboarding'))
    expect((await onboarding.findByRole('alert')).textContent).toBe('Could not load onboarding.')
    expect(onboarding.getByRole('button', { name: 'Retry' })).toBeTruthy()
    expect(await (await panel('Site headcount')).findByText('Auckland Depot')).toBeTruthy()
    expect(await (await panel('Review queue')).findByText('No candidates awaiting review.')).toBeTruthy()
    expect(await (await panel('Recent activity')).findByText('No recent activity.')).toBeTruthy()
  })

  it('AC-06.17: Retry refetches only the failed panel', async () => {
    let failing = true
    const calls: string[] = []
    mockApi((_method, url) => {
      calls.push(url.pathname)
      if (url.pathname.endsWith('/onboarding')) {
        return failing ? { status: 500 } : { status: 200, body: [] }
      }
      return empty[url.pathname.replace('/api/admin/dashboard/', '') as keyof Replies] ?? { status: 404 }
    })
    renderApp('/')
    const onboarding = (await panel('Onboarding'))
    await onboarding.findByRole('alert')
    await (await panel('Recent activity')).findByText('No recent activity.')
    calls.length = 0
    failing = false

    fireEvent.click(onboarding.getByRole('button', { name: 'Retry' }))

    expect(await onboarding.findByText('No employees are onboarding.')).toBeTruthy()
    expect(calls).toEqual(['/api/admin/dashboard/onboarding'])
  })
})
