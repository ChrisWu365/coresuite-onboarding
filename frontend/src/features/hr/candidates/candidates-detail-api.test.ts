import { beforeEach, describe, expect, it, vi } from 'vitest'
import { CandidateApiError } from '@/api/candidate-api-error'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, issuedLink } from '@/test/candidates'
import { mockApiResponse } from '@/test/render-app'
import {
  activateCandidate,
  closeCandidate,
  requestChanges,
  getCandidate,
  regenerateLink,
  approveCandidate,
  uploadDocument,
} from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const lastRequest = () => vi.mocked(fetch).mock.calls.at(-1)![0] as Request
const lastPath = () => new URL(lastRequest().url).pathname

async function failure(call: Promise<unknown>): Promise<CandidateApiError> {
  const error = await call.then(
    () => undefined,
    (reason: unknown) => reason,
  )
  expect(error).toBeInstanceOf(CandidateApiError)
  return error as CandidateApiError
}

const conflict = { status: 409, title: 'Conflict', errors: { status: ['Not allowed now.'] } }

describe('getCandidate', () => {
  it('returns the detail', async () => {
    mockApiResponse(200, detailOf())

    expect(await getCandidate(detailId)).toEqual(detailOf())
    expect(lastRequest().method).toBe('GET')
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}`)
    expect(lastRequest().headers.get('Authorization')).toBe('Bearer token-123')
  })

  it('throws for an unknown candidate', async () => {
    mockApiResponse(404, { status: 404, title: 'Not found' })

    expect((await failure(getCandidate(detailId))).message).toBe('Not found')
  })
})

describe('approveCandidate', () => {
  const result = { candidate: detailOf(), submissionUrl: 'https://example.test/onboard/x', expiresAt: '2026-12-10T00:00:00Z', email: 'Sent' }

  it('AC-13.12 posts the pay rate and returns the candidate with the new link', async () => {
    mockApiResponse(200, result)

    expect(await approveCandidate(detailId, { payRate: 25 })).toEqual(result)
    expect(lastRequest().method).toBe('POST')
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/approve`)
    expect(await lastRequest().clone().json()).toEqual({ payRate: 25 })
  })

  it('AC-13.13 maps the converter failure (502) onto the status message', async () => {
    mockApiResponse(502, { status: 502, title: 'Bad Gateway', detail: 'The agreement could not be generated.' })

    const error = await failure(approveCandidate(detailId, {}))

    expect(error.status).toBe(502)
    expect(error.fieldErrors).toEqual({ status: ['The agreement could not be generated.'] })
  })
})

describe('closeCandidate and requestChanges', () => {
  it.each([
    ['close', (id: string, reason: string) => closeCandidate(id, { reason })],
    ['request-changes', requestChanges],
  ] as const)('posts the reason to %s', async (action, call) => {
    mockApiResponse(200, detailOf())

    await call(detailId, 'Because')

    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/${action}`)
    expect(await lastRequest().clone().json()).toEqual({ reason: 'Because' })
  })

  it('carries the validation message for the reason', async () => {
    mockApiResponse(400, { status: 400, title: 'Validation failed', errors: { reason: ['Reason is required.'] } })

    expect((await failure(closeCandidate(detailId, { reason: '' }))).fieldErrors).toEqual({ reason: ['Reason is required.'] })
  })
})

describe('regenerateLink', () => {
  it('posts the email option and returns the new link', async () => {
    mockApiResponse(200, issuedLink)

    expect(await regenerateLink(detailId, true)).toEqual(issuedLink)
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/link`)
    expect(await lastRequest().clone().json()).toEqual({ sendEmail: true })
  })

  it('throws on a conflict', async () => {
    mockApiResponse(409, conflict)

    await failure(regenerateLink(detailId, false))
  })
})

describe('activateCandidate', () => {
  it('AC-17.3 posts to activate and returns the employee', async () => {
    const employee = { id: 'emp-1', candidateId: detailId }
    mockApiResponse(200, employee)

    expect(await activateCandidate(detailId)).toEqual(employee)
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/activate`)
    expect(lastRequest().method).toBe('POST')
  })

  it('AC-17.8 AC-17.9 AC-17.10 throws on a conflict', async () => {
    mockApiResponse(409, conflict)

    await failure(activateCandidate(detailId))
  })
})

describe('uploadDocument', () => {
  it('posts the file and type as multipart form data', async () => {
    const document = { id: 'doc-1', documentTypeId: 6 }
    mockApiResponse(201, document)
    const append = vi.spyOn(FormData.prototype, 'append')
    const file = new File(['%PDF-1.4'], 'cv.pdf', { type: 'application/pdf' })

    expect(await uploadDocument(detailId, 6, file)).toEqual(document)
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/documents`)
    expect(lastRequest().headers.get('Content-Type')).toMatch(/^multipart\/form-data; boundary=/)
    expect(append).toHaveBeenCalledWith('file', file, 'cv.pdf')
    expect(append).toHaveBeenCalledWith('documentTypeId', '6')
    append.mockRestore()
  })

  it('carries the type validation message', async () => {
    mockApiResponse(400, { status: 400, title: 'Validation failed', errors: { documentTypeId: ['Unknown document type.'] } })

    const error = await failure(uploadDocument(detailId, 99, new File(['x'], 'a.pdf')))

    expect(error.fieldErrors).toEqual({ documentTypeId: ['Unknown document type.'] })
  })
})
