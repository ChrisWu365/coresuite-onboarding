import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { removeUser } from '@/auth/__mocks__/userManager'
import { getAccessToken, signIn } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { api, setActiveTenant } from './client'

vi.mock('@/auth/userManager')

const flag = 'coresuite.auth.redirected-after-401'

function sentRequest(): Request {
  return vi.mocked(fetch).mock.calls[0]![0] as Request
}

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('bearer token', () => {
  it('is attached when a token exists', async () => {
    mockApiResponse(200, {})

    await api.GET('/api/admin/me')

    expect(sentRequest().headers.get('Authorization')).toBe('Bearer token-123')
    expect(new URL(sentRequest().url).pathname).toBe('/api/admin/me')
  })

  it('is absent when there is no token', async () => {
    vi.mocked(getAccessToken).mockResolvedValue(null)
    mockApiResponse(200, {})

    await api.GET('/api/admin/me')

    expect(sentRequest().headers.has('Authorization')).toBe(false)
  })
})

describe('tenant header', () => {
  afterEach(() => setActiveTenant(null))

  it('AC-29.30 is sent on admin requests once the tenant is known', async () => {
    setActiveTenant('tenant-1')
    mockApiResponse(200, [])

    await api.GET('/api/admin/sites')

    expect(sentRequest().headers.get('X-Tenant-Id')).toBe('tenant-1')
  })

  it('AC-29.30 is not sent while the tenant is unknown', async () => {
    mockApiResponse(200, {})

    await api.GET('/api/admin/me')

    expect(sentRequest().headers.has('X-Tenant-Id')).toBe(false)
  })

  it('AC-29.30 is never sent on public portal requests', async () => {
    setActiveTenant('tenant-1')
    mockApiResponse(200, {})

    await api.GET('/api/public/candidates/{token}/summary', { params: { path: { token: 'abc' } } })

    expect(new URL(sentRequest().url).pathname).toBe('/api/public/candidates/abc/summary')
    expect(sentRequest().headers.has('X-Tenant-Id')).toBe(false)
  })
})

describe('401 handling', () => {
  it('clears the redirect flag on any non-401 response', async () => {
    sessionStorage.setItem(flag, '1')
    mockApiResponse(403, { title: 'Forbidden' })

    const { error } = await api.GET('/api/admin/me')

    expect(sessionStorage.getItem(flag)).toBeNull()
    expect(error?.title).toBe('Forbidden')
    expect(signIn).not.toHaveBeenCalled()
  })

  it('sets the flag and signs in again on the first 401', async () => {
    mockApiResponse(401)

    const { response } = await api.GET('/api/admin/me')

    expect(sessionStorage.getItem(flag)).not.toBeNull()
    expect(signIn).toHaveBeenCalledOnce()
    expect(removeUser).not.toHaveBeenCalled()
    expect(response.status).toBe(401)
  })

  it('stops on a second 401: removes the user, clears the flag and does not redirect', async () => {
    sessionStorage.setItem(flag, '1')
    mockApiResponse(401)

    const { response } = await api.GET('/api/admin/me')

    expect(signIn).not.toHaveBeenCalled()
    expect(removeUser).toHaveBeenCalledOnce()
    expect(sessionStorage.getItem(flag)).toBeNull()
    expect(response.status).toBe(401)
  })
})

describe('when sessionStorage throws', () => {
  beforeEach(() => {
    const blocked = () => {
      throw new DOMException('storage is blocked', 'SecurityError')
    }
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(blocked)
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(blocked)
    vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(blocked)
  })

  it('still returns successful responses', async () => {
    mockApiResponse(200, { email: 'admin@example.com' })

    const { data } = await api.GET('/api/admin/me')

    expect(data?.email).toBe('admin@example.com')
  })

  it('still signs in again on a 401', async () => {
    mockApiResponse(401)

    const { response } = await api.GET('/api/admin/me')

    expect(signIn).toHaveBeenCalledOnce()
    expect(response.status).toBe(401)
  })
})
