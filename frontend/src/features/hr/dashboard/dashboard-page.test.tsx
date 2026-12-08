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
type Replies = Partial<Record<'review-queue' | 'activation-queue' | 'site-headcount' | 'activity', Reply>>

const empty: Required<Replies> = {
  'review-queue': { status: 200, body: { count: 0, items: [] } },
  'activation-queue': { status: 200, body: { count: 0, items: [] } },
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

describe('activation queue panel', () => {
  it('AC-17.1: shows the count and links each candidate in the server order with the induction signed date', async () => {
    serve({
      'activation-queue': {
        status: 200,
        body: {
          count: 2,
          items: [
            { id: ada, fullName: 'Ada Lovelace', inductionSignedAt: '2026-12-02T23:30:00Z' },
            { id: grace, fullName: 'Grace Hopper', inductionSignedAt: '2026-12-05T01:00:00Z' },
          ],
        },
      },
    })
    renderApp('/')

    const queue = await panel('Ready for activation')
    expect((await queue.findByLabelText('Candidates ready for activation')).textContent).toBe('2')
    expect(queue.getAllByRole('link').map((link) => link.textContent)).toEqual(['Ada Lovelace', 'Grace Hopper'])
    expect(queue.getByRole('link', { name: 'Ada Lovelace' }).getAttribute('href')).toBe(`/candidates/${ada}`)
    expect(queue.getAllByRole('listitem')[0]!.textContent).toMatch(/Signed 3 Dec 2026, 12:30\spm$/)
  })

  it('AC-17.1: shows no signed date for a candidate without an induction (moved by a migration)', async () => {
    serve({ 'activation-queue': { status: 200, body: { count: 1, items: [{ id: ada, fullName: 'Ada Lovelace', inductionSignedAt: null }] } } })
    renderApp('/')

    const queue = await panel('Ready for activation')
    expect((await queue.findByRole('link', { name: 'Ada Lovelace' })).textContent).toBe('Ada Lovelace')
    expect(queue.getAllByRole('listitem')[0]!.textContent).toBe('Ada Lovelace')
  })

  it('AC-17.1: shows an empty state when no candidate is ready', async () => {
    serve()
    renderApp('/')

    expect(await (await panel('Ready for activation')).findByText('No candidates are ready for activation.')).toBeTruthy()
  })

  it('AC-17.14: the onboarding panel is gone and its endpoint is not called', async () => {
    const calls = serve()
    renderApp('/')

    await panel('Ready for activation')
    expect(screen.queryByRole('region', { name: 'Onboarding' })).toBeNull()
    expect(calls).not.toContain('/api/admin/dashboard/onboarding')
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

    for (const name of ['Review queue', 'Ready for activation', 'Site headcount', 'Recent activity']) {
      expect((await screen.findByRole('region', { name })).textContent).toContain('Loading…')
    }
  })

  it('AC-06.17: a failing panel shows an error and Retry while the others stay filled', async () => {
    serve({ 'activation-queue': { status: 500 }, 'site-headcount': { status: 200, body: [{ siteId, siteName: 'Auckland Depot', headcount: 1 }] } })
    renderApp('/')

    const queue = await panel('Ready for activation')
    expect((await queue.findByRole('alert')).textContent).toBe('Could not load ready for activation.')
    expect(queue.getByRole('button', { name: 'Retry' })).toBeTruthy()
    expect(await (await panel('Site headcount')).findByText('Auckland Depot')).toBeTruthy()
    expect(await (await panel('Review queue')).findByText('No candidates awaiting review.')).toBeTruthy()
    expect(await (await panel('Recent activity')).findByText('No recent activity.')).toBeTruthy()
  })

  it('AC-06.17: Retry refetches only the failed panel', async () => {
    let failing = true
    const calls: string[] = []
    mockApi((_method, url) => {
      calls.push(url.pathname)
      if (url.pathname.endsWith('/activation-queue')) {
        return failing ? { status: 500 } : { status: 200, body: { count: 0, items: [] } }
      }
      return empty[url.pathname.replace('/api/admin/dashboard/', '') as keyof Replies] ?? { status: 404 }
    })
    renderApp('/')
    const queue = await panel('Ready for activation')
    await queue.findByRole('alert')
    await (await panel('Recent activity')).findByText('No recent activity.')
    calls.length = 0
    failing = false

    fireEvent.click(queue.getByRole('button', { name: 'Retry' }))

    expect(await queue.findByText('No candidates are ready for activation.')).toBeTruthy()
    expect(calls).toEqual(['/api/admin/dashboard/activation-queue'])
  })
})
