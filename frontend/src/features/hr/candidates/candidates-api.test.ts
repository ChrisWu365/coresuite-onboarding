import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { ada, issuedLink } from '@/test/candidates'
import { mockApiResponse } from '@/test/render-app'
import { CandidateApiError } from '@/api/candidate-api-error'
import { createCandidate, listCandidates } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function failure(call: Promise<unknown>): Promise<CandidateApiError> {
  const error = await call.then(
    () => undefined,
    (reason: unknown) => reason,
  )
  expect(error).toBeInstanceOf(CandidateApiError)
  return error as CandidateApiError
}

function lastRequest() {
  return vi.mocked(fetch).mock.calls.at(-1)![0] as Request
}

describe('listCandidates', () => {
  it('returns the page and sends no filter without one', async () => {
    mockApiResponse(200, { items: [ada] })

    expect(await listCandidates()).toEqual({ items: [ada] })
    expect(new URL(lastRequest().url).search).toBe('')
    expect(lastRequest().headers.get('Authorization')).toBe('Bearer token-123')
  })

  it('AC-52.9 sends the filters, order and page by their names', async () => {
    mockApiResponse(200, { items: [] })

    await listCandidates({ status: 'PendingReview', sort: 'Name', page: 2 })

    expect(new URL(lastRequest().url).search).toBe('?status=PendingReview&sort=Name&page=2')
  })

  it('throws a CandidateApiError for a failed call', async () => {
    mockApiResponse(500, { status: 500, title: 'Server error' })

    const error = await failure(listCandidates())

    expect(error.message).toBe('Server error')
    expect(error.fieldErrors).toEqual({})
  })
})

describe('createCandidate', () => {
  const input = { fullName: 'Grace Hopper', email: 'grace@example.com', positionTitle: 'Admiral', payRate: 31.25, mobilePhone: '021 555 0123', startDate: '2026-12-14', requireReviewBeforeContract: false, contractTemplateId: '55555555-5555-4555-8555-555555555555', sendEmail: true }

  it('AC-10.1 posts the candidate with pay rate and mobile phone and returns the link response', async () => {
    mockApiResponse(201, issuedLink)

    expect(await createCandidate(input)).toEqual(issuedLink)
    expect(lastRequest().method).toBe('POST')
    expect(new URL(lastRequest().url).pathname).toBe('/api/admin/candidates')
    expect(await lastRequest().clone().json()).toEqual(input)
  })

  it('carries the field errors of a validation answer', async () => {
    mockApiResponse(400, { status: 400, title: 'Validation failed', errors: { email: ['Bad email.'] } })

    const error = await failure(createCandidate(input))

    expect(error.message).toBe('Validation failed')
    expect(error.fieldErrors).toEqual({ email: ['Bad email.'] })
  })

  it('falls back to a generic message when the answer has no body', async () => {
    mockApiResponse(502)

    const error = await failure(createCandidate(input))

    expect(error.message).toBe('The request failed')
  })
})
