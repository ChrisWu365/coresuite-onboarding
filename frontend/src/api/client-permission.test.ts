import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { ApiFieldError, errorMessage, failureMessage, permissionDeniedMessage } from './api-field-error'
import { api, onPermissionDenied, onTenantAccessLost } from './client'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => vi.restoreAllMocks())

describe('a refusal because the role lacks the permission, as the API client sees it', () => {
  it('AC-31.21 reports a 403 permission_denied once, and leaves the body to the caller', async () => {
    const heard = vi.fn()
    const lost = vi.fn()
    const stop = [onPermissionDenied(heard), onTenantAccessLost(lost)]
    mockApiResponse(403, { title: 'Forbidden', reason: 'permission_denied' })

    const { error } = await api.GET('/api/admin/sites')
    stop.forEach((off) => off())

    expect(heard).toHaveBeenCalledOnce()
    expect(lost).not.toHaveBeenCalled()
    expect((error as { reason?: string }).reason).toBe('permission_denied')
  })

  it.each([
    ['another reason', 403, { reason: 'tenant_forbidden' }, '/api/admin/sites'],
    ['a 500', 500, { reason: 'permission_denied' }, '/api/admin/sites'],
    ['the /me request itself', 403, { reason: 'permission_denied' }, '/api/admin/me'],
    ['a public path', 403, { reason: 'permission_denied' }, '/api/public/candidates/x'],
  ] as const)('AC-31.21 stays quiet for %s', async (_name, status, body, path) => {
    const heard = vi.fn()
    const stop = onPermissionDenied(heard)
    mockApiResponse(status, body)

    await api.GET(path as '/api/admin/sites')
    stop()

    expect(heard).not.toHaveBeenCalled()
  })
})

describe('the message of a refused action', () => {
  const refusal = { title: 'Forbidden', detail: 'You do not have permission to do this.', reason: 'permission_denied' } as ConstructorParameters<typeof ApiFieldError>[0]

  it('AC-31.21 is the same wording in every form, dialog and download', () => {
    const error = new ApiFieldError(refusal, 403)

    expect(error.message).toBe(permissionDeniedMessage)
    expect(error.permissionDenied).toBe(true)
    expect(errorMessage(error)).toBe('You do not have permission to do this.')
    expect(failureMessage(error, 'Could not download x.')).toBe('You do not have permission to do this.')
  })

  it('AC-31.21 leaves every other failure as it was', () => {
    const other = new ApiFieldError({ title: 'Forbidden', reason: 'tenant_suspended' } as ConstructorParameters<typeof ApiFieldError>[0], 403)

    expect(other.permissionDenied).toBe(false)
    expect(other.message).toBe('Forbidden')
    expect(failureMessage(other, 'Could not download x.')).toBe('Could not download x.')
    expect(failureMessage(new Error('x'), 'Could not download x.')).toBe('Could not download x.')
    expect(new ApiFieldError({ title: 'Nope', reason: 'permission_denied' } as ConstructorParameters<typeof ApiFieldError>[0], 409).permissionDenied).toBe(false)
  })
})
