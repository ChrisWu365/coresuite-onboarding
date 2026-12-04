import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiFieldError } from '@/api/api-field-error'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { assignSite, endAssignment, listSiteAssignments } from './assignments-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function failure(call: Promise<unknown>): Promise<ApiFieldError> {
  const error = await call.then(
    () => undefined,
    (reason: unknown) => reason,
  )
  expect(error).toBeInstanceOf(ApiFieldError)
  return error as ApiFieldError
}

describe('assignments api errors', () => {
  it('carries the HTTP status of a failed assign', async () => {
    mockApiResponse(404, { status: 404, title: 'Not Found' })
    const input = { siteId: 's-1', roleAtSite: 'Chef', startDate: '2026-12-07' }

    expect((await failure(assignSite('e-1', input))).status).toBe(404)
  })

  it('carries the HTTP status of a failed end', async () => {
    mockApiResponse(409, { status: 409, title: 'Conflict' })

    expect((await failure(endAssignment('e-1', 'a-1', '2026-12-08'))).status).toBe(409)
  })

  it('carries the HTTP status of a failed site assignments load', async () => {
    mockApiResponse(500, { status: 500, title: 'Boom' })

    expect((await failure(listSiteAssignments('s-1'))).status).toBe(500)
  })
})
