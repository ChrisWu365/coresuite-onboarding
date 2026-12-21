import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { api, onTenantAccessLost } from './client'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => vi.restoreAllMocks())

describe('a company that lost access, as the API client sees it', () => {
  it.each(['tenant_suspended', 'tenant_expired', 'tenant_forbidden'] as const)('AC-37.10 AC-33.23 reports a 403 with reason %s and leaves the body to the caller', async (reason) => {
    const heard = vi.fn()
    const stop = onTenantAccessLost(heard)
    mockApiResponse(403, { title: 'Forbidden', reason })

    const { error, response } = await api.GET('/api/admin/sites')
    stop()

    expect(heard).toHaveBeenCalledExactlyOnceWith(reason)
    expect(response.status).toBe(403)
    expect((error as { reason?: string }).reason).toBe(reason)
  })

  it.each([
    ['another 403 reason', 403, { reason: 'something_else' }, '/api/admin/sites'],
    ['a 403 without a body', 403, undefined, '/api/admin/sites'],
    ['a 500', 500, { reason: 'tenant_suspended' }, '/api/admin/sites'],
    ['the /me request itself', 403, { reason: 'tenant_suspended' }, '/api/admin/me'],
  ] as const)('AC-37.10 stays quiet for %s', async (_name, status, body, path) => {
    const heard = vi.fn()
    const stop = onTenantAccessLost(heard)
    mockApiResponse(status, body)

    await api.GET(path)
    stop()

    expect(heard).not.toHaveBeenCalled()
  })

  it('AC-37.10 stops reporting after the listener is removed', async () => {
    const heard = vi.fn()
    onTenantAccessLost(heard)()
    mockApiResponse(403, { reason: 'tenant_suspended' })

    await api.GET('/api/admin/sites')

    expect(heard).not.toHaveBeenCalled()
  })
})
