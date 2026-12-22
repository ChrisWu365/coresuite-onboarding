import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiFieldError } from '@/api/api-field-error'
import { PlatformApiError } from '@/api/platform-api-error'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { changeCompanyExpiry, changeCompanyStatus, createCompany, getCompany, inviteOwner, listCompanies, renameCompany, resendOwnerInvitation, revokeOwnerInvitation } from './platform-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const failure = async (call: () => Promise<unknown>) => (await call().then(() => undefined, (error: unknown) => error)) as PlatformApiError

describe('platform API errors', () => {
  it.each([
    ['list', () => listCompanies()],
    ['read', () => getCompany('t')],
    ['create', () => createCompany('n', 'Trial', null)],
    ['rename', () => renameCompany('t', 'n', 1)],
    ['status', () => changeCompanyStatus('t', 'Active', null, 1)],
    ['expiry', () => changeCompanyExpiry('t', null, 1)],
    ['invite', () => inviteOwner('t', 'a@example.com')],
    ['resend', () => resendOwnerInvitation('t')],
    ['revoke', () => revokeOwnerInvitation('t')],
  ])('AC-34.13 %s throws a PlatformApiError that carries the HTTP status', async (_name, call) => {
    mockApiResponse(404, { title: 'Not Found', status: 404 })

    const error = await failure(call)

    expect(error).toBeInstanceOf(ApiFieldError)
    expect(error).toBeInstanceOf(PlatformApiError)
    expect(error.status).toBe(404)
  })

  it('AC-34.3 knows a refusal for the missing platform right by its reason', async () => {
    mockApiResponse(403, { title: 'Forbidden', status: 403, reason: 'platform_forbidden' })

    const error = await failure(() => listCompanies())

    expect(error.refused).toBe(true)
    expect(error.stale).toBe(false)
  })

  it('AC-34.3 does not take another 403 (a tenant reason) for a missing platform right', async () => {
    mockApiResponse(403, { title: 'Forbidden', status: 403, reason: 'tenant_forbidden' })

    expect((await failure(() => listCompanies())).refused).toBe(false)
  })

  it('AC-34.13 knows a stale company by its 409 reason, and not another 409', async () => {
    mockApiResponse(409, { title: 'Conflict', status: 409, reason: 'tenant_stale' })
    expect((await failure(() => renameCompany('t', 'n', 1))).stale).toBe(true)

    mockApiResponse(409, { title: 'Conflict', status: 409, reason: 'owner_exists', errors: { status: ['Has an owner'] } })
    const other = await failure(() => inviteOwner('t', 'a@example.com'))
    expect(other.stale).toBe(false)
    expect(other.fieldErrors).toEqual({ status: ['Has an owner'] })
  })

  it('AC-34.8 maps the readable detail of a 502 under `status`', async () => {
    mockApiResponse(502, { title: 'Bad Gateway', status: 502, detail: 'The invitation email could not be sent.' })

    expect((await failure(() => inviteOwner('t', 'a@example.com'))).fieldErrors).toEqual({ status: ['The invitation email could not be sent.'] })
  })

  it('AC-34.6 keeps the 400 field errors', async () => {
    mockApiResponse(400, { title: 'Invalid', status: 400, errors: { name: ['In use'], expiresOn: ['Past'] } })

    expect((await failure(() => createCompany('n', 'Trial', '2020-01-01'))).fieldErrors).toEqual({ name: ['In use'], expiresOn: ['Past'] })
  })
})
