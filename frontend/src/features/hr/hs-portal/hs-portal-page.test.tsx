import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken, signIn } from '@/auth/userManager'
import * as saveBlob from '@/features/hr/shared/save-blob'
import { isPublicPath } from '@/routes/__root'
import { renderApp } from '@/test/render-app'
import type { HsPortal, HsPortalItem } from './hs-portal-api'

vi.mock('@/auth/userManager')

const token = 'hs-tok_123'
const base = `/api/public/hs/${token}`

const itemOf = (over: Partial<HsPortalItem> = {}): HsPortalItem => ({
  id: 'a-1',
  title: 'Fire safety',
  description: 'Know the exits.',
  version: 2,
  status: 'Pending',
  // 2026-12-05 23:30 UTC is 6 Dec 12:30 pm in Auckland (NZDT, UTC+13).
  assignedAt: '2026-12-05T23:30:00Z',
  acknowledgedAt: null,
  ...over,
})

const portalOf = (items: HsPortalItem[]): HsPortal => ({ firstName: 'Ada', expiresAt: '2026-12-13T00:00:00Z', items })

type Reply = { status: number; body?: unknown; blob?: boolean }
type Handlers = { get?: () => Reply; content?: () => Reply; ack?: () => Reply }

function serve(handlers: Handlers) {
  const calls: { method: string; path: string; authorization: string | null }[] = []
  vi.mocked(fetch).mockImplementation((input) => {
    const request = input as Request
    const path = new URL(request.url).pathname
    calls.push({ method: request.method, path, authorization: request.headers.get('Authorization') })
    let reply: Reply = { status: 500 }
    if (request.method === 'GET' && path === base) reply = handlers.get?.() ?? reply
    else if (request.method === 'GET' && path.endsWith('/content')) reply = handlers.content?.() ?? reply
    else if (request.method === 'POST') reply = handlers.ack?.() ?? reply
    if (reply.blob) return Promise.resolve(new Response('%PDF-1.4', { status: 200, headers: { 'Content-Type': 'application/pdf' } }))
    return Promise.resolve(
      new Response(reply.body === undefined ? null : JSON.stringify(reply.body), { status: reply.status, headers: { 'Content-Type': 'application/json' } }),
    )
  })
  return calls
}

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
  vi.mocked(signIn).mockReset()
})

const open = () => renderApp(`/hs/${token}`)

describe('public route', () => {
  it('matches paths under /hs/ only', () => {
    expect(isPublicPath('/hs/abc')).toBe(true)
    expect(isPublicPath('/hs')).toBe(false)
    expect(isPublicPath('/hs-documents/abc')).toBe(false)
    expect(isPublicPath('/employees/hs/abc')).toBe(false)
  })

  it('renders without sign-in, the admin shell or any authenticated request', async () => {
    const calls = serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }) })

    open()

    expect(await screen.findByRole('heading', { name: 'Hello Ada' })).toBeTruthy()
    expect(signIn).not.toHaveBeenCalled()
    expect(getAccessToken).not.toHaveBeenCalled()
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(calls.map((call) => call.path)).toEqual([base])
    expect(calls.every((call) => call.authorization === null)).toBe(true)
  })
})

describe('AC-05.11a the employee list', () => {
  it('shows each item with version, status, description and Auckland dates, and the expiry', async () => {
    serve({
      get: () => ({
        status: 200,
        body: portalOf([itemOf(), itemOf({ id: 'a-2', title: 'Manual handling', version: 1, status: 'Acknowledged', acknowledgedAt: '2026-12-06T01:00:00Z', description: null })]),
      }),
    })

    open()

    expect(await screen.findByText(/This link expires 13 Dec 2026, 1:00 pm/)).toBeTruthy()
    const pending = within(screen.getByRole('heading', { name: /Fire safety/ }).closest('li')!)
    expect(pending.getByText('v2')).toBeTruthy()
    expect(pending.getByText('Know the exits.')).toBeTruthy()
    expect(pending.getByText('Pending').className).toContain('bg-amber-50')
    expect(pending.getByText(/Assigned 6 Dec 2026, 12:30 pm/)).toBeTruthy()
    expect(pending.getByRole('button', { name: 'I have read and acknowledge' })).toBeTruthy()
    const done = within(screen.getByRole('heading', { name: /Manual handling/ }).closest('li')!)
    expect(done.getByText('Acknowledged').className).toContain('bg-emerald-50')
    expect(done.getByText(/Acknowledged 6 Dec 2026, 2:00 pm/)).toBeTruthy()
    expect(done.queryByRole('button', { name: 'I have read and acknowledge' })).toBeNull()
    expect(done.getByRole('button', { name: 'Download PDF' })).toBeTruthy()
  })

  it('says so when there is nothing to acknowledge', async () => {
    serve({ get: () => ({ status: 200, body: portalOf([]) }) })
    open()
    expect(await screen.findByText('You have no H&S documents to acknowledge.')).toBeTruthy()
  })

  it('shows a loading state, then an error with Try again that reloads', async () => {
    let failing = true
    serve({ get: () => (failing ? { status: 500, body: { title: 'x' } } : { status: 200, body: portalOf([itemOf()]) }) })
    open()
    expect((await screen.findByRole('status')).textContent).toBe('Loading…')
    expect((await screen.findByRole('alert')).textContent).toBe('We could not load your documents. Please try again.')

    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'Hello Ada' })).toBeTruthy()
  })

  it('downloads the exact version through the token endpoint, with no prior step needed to acknowledge', async () => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const calls = serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }), content: () => ({ status: 200, blob: true }) })
    open()

    fireEvent.click(await screen.findByRole('button', { name: 'Download PDF' }))

    await vi.waitFor(() => expect(save).toHaveBeenCalledOnce())
    expect(save.mock.calls[0]![1]).toBe('Fire safety v2.pdf')
    expect(calls.at(-1)!.path).toBe(`${base}/acknowledgements/a-1/content`)
  })

  it('shows a message when the download fails', async () => {
    serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }), content: () => ({ status: 500 }) })
    open()

    fireEvent.click(await screen.findByRole('button', { name: 'Download PDF' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Something went wrong. Please try again.')
  })
})

describe('AC-05.12 acknowledging', () => {
  it('acknowledges in one click and updates the card in place', async () => {
    const calls = serve({
      get: () => ({ status: 200, body: portalOf([itemOf()]) }),
      ack: () => ({ status: 200, body: { item: itemOf({ status: 'Acknowledged', acknowledgedAt: '2026-12-06T01:00:00Z' }) } }),
    })
    open()

    fireEvent.click(await screen.findByRole('button', { name: 'I have read and acknowledge' }))

    expect(await screen.findByText('Acknowledged')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'I have read and acknowledge' })).toBeNull()
    expect(calls.filter((call) => call.method === 'POST').map((call) => call.path)).toEqual([`${base}/acknowledgements/a-1`])
    expect(calls.filter((call) => call.method === 'GET')).toHaveLength(1)
  })

  it('AC-05.20 refetches the list on 409 superseded', async () => {
    let listed = [itemOf()]
    const calls = serve({ get: () => ({ status: 200, body: portalOf(listed) }), ack: () => ({ status: 409, body: { errors: { status: ['superseded'] } } }) })
    open()
    const button = await screen.findByRole('button', { name: 'I have read and acknowledge' })

    listed = [itemOf({ id: 'a-3', version: 3 })]
    fireEvent.click(button)

    expect(await screen.findByText('v3')).toBeTruthy()
    expect(screen.queryByText('v2')).toBeNull()
    expect(calls.filter((call) => call.method === 'GET')).toHaveLength(2)
  })

  it('shows an error for an unexpected failure and keeps the button', async () => {
    serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }), ack: () => ({ status: 500 }) })
    open()

    fireEvent.click(await screen.findByRole('button', { name: 'I have read and acknowledge' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Something went wrong. Please try again.')
    expect(screen.getByRole('button', { name: 'I have read and acknowledge' })).toBeTruthy()
  })

  it('replaces the page with the expired message when the link expires meanwhile', async () => {
    serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }), ack: () => ({ status: 403, body: { reason: 'expired' } }) })
    open()

    fireEvent.click(await screen.findByRole('button', { name: 'I have read and acknowledge' }))

    expect(await screen.findByRole('heading', { name: 'This link has expired, ask HR for a new one' })).toBeTruthy()
  })

  it('treats a 404 on the PDF as a superseded item and reloads, not as an invalid link', async () => {
    const calls = serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }), content: () => ({ status: 404 }) })
    open()

    fireEvent.click(await screen.findByRole('button', { name: 'Download PDF' }))

    await vi.waitFor(() => expect(calls.filter((call) => call.method === 'GET' && call.path === base)).toHaveLength(2))
    expect(screen.queryByRole('heading', { name: 'This link is not valid' })).toBeNull()
  })
})

describe('AC-05.15 blocked links', () => {
  it.each([
    [404, undefined, 'This link is not valid'],
    [403, { reason: 'expired' }, 'This link has expired, ask HR for a new one'],
    [403, { reason: 'locked' }, 'This link is no longer active'],
  ])('shows the matching message for %i %j and nothing about the documents', async (status, body, title) => {
    serve({ get: () => ({ status, body }) })

    open()

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expect(screen.queryByText(/Fire safety/)).toBeNull()
    expect(screen.queryByRole('complementary')).toBeNull()
  })

  it('shows the too-many-attempts message on 429', async () => {
    serve({ get: () => ({ status: 429, body: { title: 'Too Many Requests' } }) })

    open()

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
  })

  it('does not treat an unrecognised 403 as a block', async () => {
    serve({ get: () => ({ status: 403, body: { reason: 'other' } }) })
    open()
    expect(await screen.findByText('Something went wrong')).toBeTruthy()
  })
})

describe('items that disappear', () => {
  it('AC-05.20 tells the employee the list was refreshed after a 409 superseded', async () => {
    let listed = [itemOf()]
    serve({ get: () => ({ status: 200, body: portalOf(listed) }), ack: () => ({ status: 409, body: { errors: { status: ['superseded'] } } }) })
    open()
    const button = await screen.findByRole('button', { name: 'I have read and acknowledge' })

    listed = [itemOf({ id: 'a-3', version: 3 })]
    fireEvent.click(button)

    expect((await screen.findByRole('status')).textContent).toBe('This document has been updated. The list has been refreshed.')
    expect(await screen.findByText('v3')).toBeTruthy()
  })

  it('AC-05.15 shows "This link is not valid" when the PDF is gone and the refreshed list is 404 too', async () => {
    let listed: Reply = { status: 200, body: portalOf([itemOf()]) }
    serve({ get: () => listed, content: () => ({ status: 404 }) })
    open()
    const button = await screen.findByRole('button', { name: 'Download PDF' })

    listed = { status: 404 }
    fireEvent.click(button)

    expect(await screen.findByRole('heading', { name: 'This link is not valid' })).toBeTruthy()
  })
})
