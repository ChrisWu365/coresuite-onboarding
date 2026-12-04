import { beforeEach, describe, expect, it, vi } from 'vitest'
import { SiteApiError } from '@/api/site-api-error'
import { listSites } from '@/api/sites-list-api'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { saveSite, setSiteActive } from './sites-api'

vi.mock('@/auth/userManager')

const id = '11111111-1111-4111-8111-111111111111'

async function failure(call: Promise<unknown>): Promise<SiteApiError> {
  const error = await call.then(
    () => undefined,
    (reason: unknown) => reason,
  )
  expect(error).toBeInstanceOf(SiteApiError)
  return error as SiteApiError
}

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('SiteApiError', () => {
  it('carries the field errors of a ValidationProblemDetails answer', async () => {
    mockApiResponse(409, { status: 409, title: 'Conflict', errors: { name: ['A site with this name already exists.'] } })

    const error = await failure(saveSite(undefined, { name: 'Depot', address: '' }))

    expect(error.message).toBe('Conflict')
    expect(error.fieldErrors).toEqual({ name: ['A site with this name already exists.'] })
  })

  it('has no field errors for a plain ProblemDetails answer', async () => {
    mockApiResponse(404, { status: 404, title: 'Not Found' })

    const error = await failure(setSiteActive(id, false))

    expect(error.message).toBe('Not Found')
    expect(error.fieldErrors).toEqual({})
  })

  it('falls back to a generic message when the answer has no body', async () => {
    mockApiResponse(403)

    const error = await failure(listSites(false))

    expect(error.message).toBe('The request failed')
    expect(error.fieldErrors).toEqual({})
  })
})

describe('setSiteActive', () => {
  it('AC-01.34 exposes activeAssignmentCount of a 409', async () => {
    mockApiResponse(409, { status: 409, title: 'Conflict', errors: { status: ['x'] }, activeAssignmentCount: 2 })

    expect((await failure(setSiteActive(id, false))).activeAssignmentCount).toBe(2)
  })

  it('ignores a malformed activeAssignmentCount', async () => {
    mockApiResponse(409, { status: 409, title: 'Conflict', activeAssignmentCount: 'many' })

    expect((await failure(setSiteActive(id, false))).activeAssignmentCount).toBeUndefined()
  })
})

describe('saveSite', () => {
  it('returns the saved site', async () => {
    const site = { id, name: 'Depot', address: '', isActive: true, createdAt: '', updatedAt: '' }
    mockApiResponse(200, site)

    expect(await saveSite(id, { name: 'Depot', address: '' })).toEqual(site)
  })
})
