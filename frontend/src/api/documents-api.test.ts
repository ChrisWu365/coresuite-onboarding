import { beforeEach, describe, expect, it, vi } from 'vitest'
import { CandidateApiError } from '@/api/candidate-api-error'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { downloadDocument } from './documents-api'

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

describe('downloadDocument', () => {
  it('returns the file content with the bearer token', async () => {
    vi.mocked(fetch).mockImplementation(() => Promise.resolve(new Response('%PDF-1.4', { status: 200 })))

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
