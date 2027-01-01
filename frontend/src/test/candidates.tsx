import { fireEvent, screen, within } from '@testing-library/react'
import type { ContractTemplate } from '@/api/contract-templates-list-api'
import type { Candidate, CandidateDetail, CandidateLink } from '@/features/hr/candidates/candidates-api'
import { emptyAdminOnboarding } from './onboarding'
import { candidatePage, emptyBody } from './paged'
import { isShowCall, sensitiveReply } from './sensitive'
import { mockApi } from './render-app'

export const ada: Candidate = {
  id: '33333333-3333-4333-8333-333333333333',
  fullName: 'Ada Lovelace',
  email: 'ada@example.com',
  positionTitle: 'Engineer',
  status: 'PendingReview',
  stage: 'NeedsYou',
  linkExpired: false,
  tokenExpiresAt: '2026-12-10T00:00:00Z',
  submittedAt: '2026-12-02T23:30:00Z',
  createdAt: '2026-12-01T00:00:00Z',
}
export const grace: Candidate = {
  id: '44444444-4444-4444-8444-444444444444',
  fullName: 'Grace Hopper',
  email: 'grace@example.com',
  positionTitle: 'Admiral',
  status: 'Invited',
  stage: 'WaitingOnCandidate',
  linkExpired: false,
  tokenExpiresAt: '2026-12-09T00:00:00Z',
  submittedAt: null,
  createdAt: '2026-11-30T00:00:00Z',
}

export const issuedLink: CandidateLink = {
  candidate: grace,
  submissionUrl: 'https://example.test/onboard/abc123',
  expiresAt: '2026-12-10T00:00:00Z',
  email: 'Sent',
  emailProblem: null,
  contractTemplate: { contractTemplateId: '55555555-5555-4555-8555-555555555555', title: 'Standard agreement', version: 2 },
}

export const standardTemplate: ContractTemplate = {
  id: '55555555-5555-4555-8555-555555555555',
  title: 'Standard agreement',
  isActive: true,
  latestVersion: 2,
  latestPublishedAt: '2026-12-03T01:00:00Z',
  updatedAt: '2026-12-03T01:00:00Z',
}
export const casualTemplate: ContractTemplate = { ...standardTemplate, id: '66666666-6666-4666-8666-666666666666', title: 'Casual agreement', latestVersion: 1, updatedAt: '2026-12-01T01:00:00Z' }
export const retiredTemplate: ContractTemplate = { ...standardTemplate, id: '77777777-7777-4777-8777-777777777777', title: 'Retired agreement', isActive: false }

type Call = { method: string; path: string; query: string; body: unknown }
type Reply = { status: number; body?: unknown }

/** Serves the list like the real API (a page object, filtered and counted on the server); `write` answers POST. */
export function serve(
  candidates: Candidate[],
  write: (call: Call) => Reply = () => ({ status: 201, body: issuedLink }),
  detailFor?: (id: string) => CandidateDetail,
  templates: ContractTemplate[] = [standardTemplate, casualTemplate, retiredTemplate],
) {
  const calls: Call[] = []
  mockApi((method, url, body) => {
    const call = { method, path: url.pathname, query: url.search, body }
    calls.push(call)
    if (method !== 'GET') return write(call)
    // The view log is no list of candidates: with one, the page crashes as soon as the answer is shown.
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (url.pathname === '/api/admin/contract-templates') return { status: 200, body: templates }
    const requestedId = /^\/api\/admin\/candidates\/([^/]+)$/.exec(url.pathname)?.[1]
    if (requestedId && detailFor) return { status: 200, body: detailFor(requestedId) }
    return { status: 200, body: candidatePage(candidates, url) }
  })
  /** The query strings of the list requests, oldest first. */
  const lists = () => calls.filter((call) => call.method === 'GET' && call.path === '/api/admin/candidates').map((call) => call.query)
  return { calls, lists, writes: () => calls.filter((call) => call.method !== 'GET') }
}

export async function openNewCandidate() {
  fireEvent.click(await screen.findByRole('button', { name: 'New candidate' }))
  return within(await screen.findByRole('dialog', { name: 'New candidate' }))
}

export const detailId = ada.id

/** A candidate detail as the API returns it; `over` sets the fields a test cares about. */
export function detailOf(over: Partial<CandidateDetail> = {}): CandidateDetail {
  return {
    ...ada,
    dateOfBirthMasked: '•• ••• 1990',
    phone: '021 555 0100',
    addressMasked: '•••, Auckland',
    emergencyContactName: 'Charles Babbage',
    emergencyContactPhone: '021 555 0199',
    emergencyContactRelationship: 'Friend',
    reviewNote: null,
    convertedEmployeeId: null,
    updatedAt: '2026-12-02T23:30:00Z',
    history: [],
    documents: [],
    payRateSet: true,
    onboarding: emptyAdminOnboarding,
    startDate: '2026-12-14',
    requireReviewBeforeContract: true,
    contractTemplate: issuedLink.contractTemplate,
    hsDocuments: [],
    agreement: null,
    signature: null,
    induction: null,
    previousEmployment: null,
    withheld: [],
    hasEnteredDetails: false,
    closing: null,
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
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (method !== 'GET') {
      const reply = write(call)
      return reply.status === 200 && reply.body === undefined ? { status: 200, body: detail } : reply
    }
    return url.pathname.startsWith('/api/admin/candidates/')
      ? { status: 200, body: detail }
      : { status: 200, body: emptyBody(url.pathname) }
  })
  return {
    calls,
    set: (next: CandidateDetail) => {
      detail = next
    },
    writes: () => calls.filter((call) => call.method !== 'GET' && !isShowCall(call)),
  }
}
