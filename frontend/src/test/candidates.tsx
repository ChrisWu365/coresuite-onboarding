import { fireEvent, screen, within } from '@testing-library/react'
import type { Candidate, CandidateDetail, CandidateLink } from '@/features/hr/candidates/candidates-api'
import { emptyOnboarding } from './onboarding'
import { mockApi } from './render-app'

export const ada: Candidate = {
  id: '33333333-3333-4333-8333-333333333333',
  fullName: 'Ada Lovelace',
  email: 'ada@example.com',
  positionTitle: 'Engineer',
  status: 'Submitted',
  tokenExpiresAt: '2026-12-10T00:00:00Z',
  submittedAt: '2026-12-02T23:30:00Z',
  createdAt: '2026-12-01T00:00:00Z',
}
export const grace: Candidate = {
  id: '44444444-4444-4444-8444-444444444444',
  fullName: 'Grace Hopper',
  email: 'grace@example.com',
  positionTitle: 'Admiral',
  status: 'Draft',
  tokenExpiresAt: '2026-12-09T00:00:00Z',
  submittedAt: null,
  createdAt: '2026-11-30T00:00:00Z',
}

export const issuedLink: CandidateLink = {
  candidate: grace,
  submissionUrl: 'https://example.test/apply/abc123',
  expiresAt: '2026-12-10T00:00:00Z',
  emailSent: true,
}

type Call = { method: string; path: string; query: string; body: unknown }
type Reply = { status: number; body?: unknown }

/** Serves the list like the real API (`?status=` filters on the server); `write` answers POST. */
export function serve(
  candidates: Candidate[],
  write: (call: Call) => Reply = () => ({ status: 201, body: issuedLink }),
  detailFor?: (id: string) => CandidateDetail,
) {
  const calls: Call[] = []
  mockApi((method, url, body) => {
    const call = { method, path: url.pathname, query: url.search, body }
    calls.push(call)
    if (method !== 'GET') return write(call)
    const requestedId = /^\/api\/admin\/candidates\/([^/]+)$/.exec(url.pathname)?.[1]
    if (requestedId && detailFor) return { status: 200, body: detailFor(requestedId) }
    const status = url.searchParams.get('status')
    return { status: 200, body: candidates.filter((c) => !status || c.status === status) }
  })
  return { calls, writes: () => calls.filter((call) => call.method !== 'GET') }
}

export async function openNewCandidate() {
  fireEvent.click(await within(await screen.findByRole('banner')).findByRole('button', { name: 'New candidate' }))
  return within(await screen.findByRole('dialog', { name: 'New candidate' }))
}

export const detailId = ada.id

/** A candidate detail as the API returns it; `over` sets the fields a test cares about. */
export function detailOf(over: Partial<CandidateDetail> = {}): CandidateDetail {
  return {
    ...ada,
    dateOfBirth: '1990-04-02',
    phone: '021 555 0100',
    address: '1 Queen Street, Auckland',
    emergencyContactName: 'Charles Babbage',
    emergencyContactPhone: '021 555 0199',
    emergencyContactRelationship: 'Friend',
    reviewNote: null,
    convertedEmployeeId: null,
    updatedAt: '2026-12-02T23:30:00Z',
    history: [],
    documents: [],
    payRate: 22.5,
    onboarding: emptyOnboarding,
    ...over,
  }
}

/**
 * Serves one candidate's detail from mutable state: `current()` is what GET returns, so a `write`
 * handler can call `set()` to model what the server did. Writes answer 200 with the detail by default.
 */
export function serveDetail(initial: CandidateDetail, write: (call: Call) => Reply = () => ({ status: 200 })) {
  let detail = initial
  const calls: Call[] = []
  mockApi((method, url, body) => {
    const call = { method, path: url.pathname, query: url.search, body }
    calls.push(call)
    if (method !== 'GET') {
      const reply = write(call)
      return reply.status === 200 && reply.body === undefined ? { status: 200, body: detail } : reply
    }
    return url.pathname.startsWith('/api/admin/candidates/')
      ? { status: 200, body: detail }
      : { status: 200, body: [] }
  })
  return {
    calls,
    set: (next: CandidateDetail) => {
      detail = next
    },
    writes: () => calls.filter((call) => call.method !== 'GET'),
  }
}
