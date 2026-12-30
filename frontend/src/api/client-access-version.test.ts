import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { api, onAccessVersion, setActiveTenant } from './client'

vi.mock('@/auth/userManager')

const answer = (version?: string, status = 200) =>
  new Response(JSON.stringify([]), { status, headers: { 'Content-Type': 'application/json', ...(version && { 'X-Access-Version': version }) } })

const heard = vi.fn()
let stop = () => {}

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  setActiveTenant('tenant-1')
  heard.mockClear()
  stop = onAccessVersion(heard)
})

afterEach(() => {
  stop()
  setActiveTenant(null)
  vi.restoreAllMocks()
})

describe('AC-55.25 the access version of an answer', () => {
  it.each([200, 403, 404, 409])('is reported from a %s answer to a member', async (status) => {
    vi.mocked(fetch).mockResolvedValue(answer('v2', status))

    await api.GET('/api/admin/sites')

    expect(heard).toHaveBeenCalledExactlyOnceWith('v2')
  })

  it('is reported from a file download', async () => {
    vi.mocked(fetch).mockResolvedValue(answer('v2'))

    await api.GET('/api/admin/hs-documents/sample', { parseAs: 'blob' })

    expect(heard).toHaveBeenCalledExactlyOnceWith('v2')
  })

  it('is not reported without the header, or when the network fails', async () => {
    vi.mocked(fetch).mockResolvedValueOnce(answer()).mockRejectedValueOnce(new TypeError('offline'))

    await api.GET('/api/admin/sites')
    await expect(api.GET('/api/admin/sites')).rejects.toThrow('offline')

    expect(heard).not.toHaveBeenCalled()
  })

  it('is not reported from `me` or a public request', async () => {
    vi.mocked(fetch).mockImplementation(() => Promise.resolve(answer('v2')))

    await api.GET('/api/admin/me')
    await api.GET('/api/public/candidates/{token}/summary', { params: { path: { token: 'abc' } } })

    expect(heard).not.toHaveBeenCalled()
  })

  it('is ignored for a request sent before the company changed', async () => {
    let release: (response: Response) => void = () => {}
    vi.mocked(fetch).mockImplementation(() => new Promise<Response>((resolve) => (release = resolve)))

    const request = api.GET('/api/admin/sites')
    await vi.waitFor(() => expect(fetch).toHaveBeenCalled())
    setActiveTenant('tenant-2')
    release(answer('v2'))
    await request

    expect(heard).not.toHaveBeenCalled()
  })
})
