import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId as candidateId, detailOf, serveDetail } from '@/test/candidates'
import { detailId as employeeId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { completeAdminOnboarding } from '@/test/onboarding'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { shows, viewEntry } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

/** Replaces the answer to the view log on top of the page's own fake API; returns the log requests seen. */
function answerLog(handler: (url: URL, call: number) => Reply) {
  const original = vi.mocked(fetch).getMockImplementation()!
  const requests: URL[] = []
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const request = input as Request
    const url = new URL(request.url)
    if (request.method === 'GET' && url.pathname.endsWith('/sensitive-views')) {
      requests.push(url)
      const reply = handler(url, requests.length)
      return new Response(reply.body === undefined ? null : JSON.stringify(reply.body), { status: reply.status, headers: { 'Content-Type': 'application/json' } })
    }
    return original(input, init)
  })
  return requests
}

async function openCandidate(handler?: Parameters<typeof answerLog>[0]) {
  serveDetail(detailOf({ status: 'PendingReview', onboarding: completeAdminOnboarding }))
  const requests = handler ? answerLog(handler) : undefined
  renderApp(`/app/candidates/${candidateId}`)
  await screen.findByRole('heading', { name: 'Onboarding details' })
  return requests
}

const section = () => within(screen.getByRole('region', { name: 'Who viewed sensitive details' }))
const page = (items: ReturnType<typeof viewEntry>[], hasMore = false) => ({ status: 200, body: { items, hasMore } })

describe('who viewed sensitive details', () => {
  it('AC-41.15 lists who, what, groups and when in New Zealand time, in the order the server sends (newest first)', async () => {
    await openCandidate(() =>
      page([
        viewEntry({ id: 'e-2', viewerEmail: 'priya@example.com', item: 'Health declarations', personal: false, health: true, viewedAt: '2026-12-17T22:20:00Z' }),
        viewEntry({ id: 'e-1', viewerEmail: 'admin@example.com', item: 'Employment agreement (file)', pay: true, viewedAt: '2026-12-16T02:48:00Z' }),
        viewEntry({ id: 'e-0', viewerEmail: 'owner@example.com', item: 'Pay rate', purpose: 'Approve', personal: false, pay: true }),
      ]),
    )

    const log = section()
    const rows = await log.findAllByRole('row')
    expect(rows).toHaveLength(4) // header plus three entries
    expect(rows[1]!.textContent).toContain('priya@example.com')
    expect(rows[1]!.textContent).toContain('Health declarations')
    expect(rows[1]!.textContent).toContain('Health')
    expect(rows[1]!.textContent).toContain('18 Dec 2026') // 22:20 UTC is the next morning in Auckland
    expect(rows[2]!.textContent).toContain('Personal, Pay')
    expect(rows[3]!.textContent).toContain('· Approve')
    expect(log.queryByText('Show more')).toBeNull()
  })

  it('AC-41.14 shows no section and sends no request without sensitive_views.read', async () => {
    signInAs('Admin')
    const requests = await openCandidate(() => page([]))

    expect(screen.queryByRole('region', { name: 'Who viewed sensitive details' })).toBeNull()
    expect(requests).toHaveLength(0)
  })

  it('AC-41.17 says nobody has viewed the details when the list is empty', async () => {
    await openCandidate(() => page([]))

    expect(await section().findByText('Nobody has viewed these details since this log began.')).toBeTruthy()
  })

  it('AC-41.17 shows a loading state, then an error with Retry that reads the list again', async () => {
    let release = () => {}
    const gate = new Promise<void>((resolve) => {
      release = resolve
    })
    serveDetail(detailOf({ status: 'PendingReview', onboarding: completeAdminOnboarding }))
    const original = vi.mocked(fetch).getMockImplementation()!
    let attempts = 0
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).url.endsWith('/sensitive-views')) {
        attempts++
        await gate
        return attempts === 1 ? new Response(null, { status: 500 }) : new Response(JSON.stringify({ items: [viewEntry()], hasMore: false }), { status: 200, headers: { 'Content-Type': 'application/json' } })
      }
      return original(input, init)
    })
    renderApp(`/app/candidates/${candidateId}`)
    await screen.findByRole('heading', { name: 'Onboarding details' })

    expect(section().getByText('Loading…')).toBeTruthy()
    release()
    expect((await section().findByRole('alert')).textContent).toBe('The list could not be loaded.')
    fireEvent.click(section().getByRole('button', { name: 'Retry' }))
    expect(await section().findByText('admin@example.com')).toBeTruthy()
    expect(attempts).toBe(2)
  })

  it('AC-41.15 shows 20 at a time: Show more asks for the page before the last entry', async () => {
    const requests = (await openCandidate((url) =>
      url.searchParams.get('before') === 'e-1'
        ? page([viewEntry({ id: 'e-0', viewerEmail: 'older@example.com' })])
        : page([viewEntry({ id: 'e-2' }), viewEntry({ id: 'e-1', viewerEmail: 'second@example.com' })], true),
    ))!

    fireEvent.click(await section().findByRole('button', { name: 'Show more' }))

    expect(await section().findByText('older@example.com')).toBeTruthy()
    expect(section().getByText('second@example.com')).toBeTruthy()
    expect(requests.at(-1)!.searchParams.get('before')).toBe('e-1')
    expect(section().queryByRole('button', { name: 'Show more' })).toBeNull()
  })

  it('AC-41.15 reads the list again after a Show, so the new entry appears', async () => {
    const requests = (await openCandidate((_url, call) => page(call === 1 ? [] : [viewEntry({ id: 'new', item: 'Tax and bank details' })])))!
    await section().findByText('Nobody has viewed these details since this log began.')

    fireEvent.click(screen.getByRole('button', { name: 'Show tax and bank details' }))

    expect(await section().findByText('Tax and bank details')).toBeTruthy()
    expect(requests).toHaveLength(2)
  })

  it('AC-41.16 marks the entries of the candidate record on the employee page "as candidate"', async () => {
    serveEmployeeDetail(employeeDetailOf({ lifecycleStatus: 'Active' }))
    answerLog(() => page([viewEntry({ id: 'a', item: 'Tax and bank details' }), viewEntry({ id: 'b', item: 'Personal link', asCandidate: true, health: true, pay: true })]))
    renderApp(`/app/employees/${employeeId}`)
    await screen.findByRole('region', { name: 'Who viewed sensitive details' })

    const log = section()
    const rows = await log.findAllByRole('row')
    expect(rows[1]!.textContent).not.toContain('as candidate')
    expect(rows[2]!.textContent).toContain('as candidate')
    expect(rows[2]!.textContent).toContain('Personal, Health, Pay')
  })
})

describe('the pay rate behind Show on the candidate (AC-41.3)', () => {
  it('shows the rate only after Show, asks the server each time, and drops it on Hide', async () => {
    await openCandidate(() => page([]))
    const card = within(screen.getByRole('region', { name: 'Candidate' }))

    expect(card.getByText('$••.•• per hour')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Show pay rate' }))
    expect(await card.findByText('$22.50 per hour')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Hide pay rate' }))
    expect(card.getByText('$••.•• per hour')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Show pay rate' }))
    await card.findByText('$22.50 per hour')
    expect(shows.calls).toEqual(['pay-rate Show', 'pay-rate Show'])
  })

  it('AC-41.6 keeps the rate hidden and offers Try again when Show fails', async () => {
    await openCandidate(() => page([]))
    shows.fail = true
    const card = within(screen.getByRole('region', { name: 'Candidate' }))

    fireEvent.click(card.getByRole('button', { name: 'Show pay rate' }))

    expect((await card.findByRole('alert')).textContent).toContain('The details could not be loaded.')
    expect(card.getByText('$••.•• per hour')).toBeTruthy()
    await waitFor(() => expect(card.getByRole('button', { name: 'Try again' })).toBeTruthy())
  })

  it('AC-41.5 offers no Show without pay.read (the server withholds the group)', async () => {
    signInAs('Admin', ['candidates.read', 'sensitive_data.read', 'health.read'])
    serveDetail(detailOf({ status: 'PendingReview', onboarding: completeAdminOnboarding, payRateSet: null, withheld: ['Pay'] }))
    renderApp(`/app/candidates/${candidateId}`)
    await screen.findByRole('heading', { name: 'Onboarding details' })

    expect(screen.queryByRole('button', { name: 'Show pay rate' })).toBeNull()
  })
})
