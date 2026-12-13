import { vi } from 'vitest'
import type { HsPortal, HsPortalItem } from '@/features/hr/hs-portal/hs-portal-api'

export const token = 'hs-tok_123'
export const base = `/api/public/hs/${token}`

export const itemOf = (over: Partial<HsPortalItem> = {}): HsPortalItem => ({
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

export const portalOf = (items: HsPortalItem[]): HsPortal => ({ firstName: 'Ada', expiresAt: '2026-12-13T00:00:00Z', items })

export type Reply = { status: number; body?: unknown; blob?: boolean }
export type Handlers = { get?: () => Reply; content?: () => Reply; ack?: () => Reply }

export function serve(handlers: Handlers) {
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
