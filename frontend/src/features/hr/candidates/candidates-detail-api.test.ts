import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, issuedLink } from '@/test/candidates'
import { mockApiResponse } from '@/test/render-app'
import {
  CandidateApiError,
  convertCandidate,
  decideCandidate,
  downloadDocument,
  getCandidate,
  regenerateLink,
  reviewCandidate,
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

describe('reviewCandidate', () => {
  it.each(['start-review', 'approve'] as const)('posts %s without a body', async (action) => {
    mockApiResponse(200, detailOf())

    expect(await reviewCandidate(detailId, action)).toEqual(detailOf())
    expect(lastRequest().method).toBe('POST')
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/${action}`)
  })

  it('carries the 409 message', async () => {
    mockApiResponse(409, conflict)

    expect((await failure(reviewCandidate(detailId, 'approve'))).fieldErrors).toEqual({ status: ['Not allowed now.'] })
  })
})

describe('decideCandidate', () => {
  it.each(['request-changes', 'reject'] as const)('posts the reason to %s', async (action) => {
    mockApiResponse(200, detailOf())

    await decideCandidate(detailId, action, 'Because')

    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/${action}`)
    expect(await lastRequest().clone().json()).toEqual({ reason: 'Because' })
  })

  it('carries the validation message for the reason', async () => {
    mockApiResponse(400, { status: 400, title: 'Validation failed', errors: { reason: ['Reason is required.'] } })

    expect((await failure(decideCandidate(detailId, 'reject', ''))).fieldErrors).toEqual({ reason: ['Reason is required.'] })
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

describe('convertCandidate', () => {
  it('posts to convert and returns the employee', async () => {
    const employee = { id: 'emp-1', candidateId: detailId }
    mockApiResponse(201, employee)

    expect(await convertCandidate(detailId)).toEqual(employee)
    expect(lastPath()).toBe(`/api/admin/candidates/${detailId}/convert`)
  })

  it('throws on a conflict', async () => {
    mockApiResponse(409, conflict)

    await failure(convertCandidate(detailId))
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

describe('downloadDocument', () => {
  it('returns the file content with the bearer token', async () => {
    vi.mocked(fetch).mockImplementation(async () => new Response('%PDF-1.4', { status: 200 }))

    const blob = await downloadDocument('doc-1')

    expect(await blob.text()).toBe('%PDF-1.4')
    expect(lastPath()).toBe('/api/admin/documents/doc-1/content')
    expect(lastRequest().headers.get('Authorization')).toBe('Bearer token-123')
  })

  it('throws when the file is missing', async () => {
    mockApiResponse(404, { status: 404, title: 'Document file not found' })

    expect((await failure(downloadDocument('doc-1'))).message).toBe('Document file not found')
  })
})
