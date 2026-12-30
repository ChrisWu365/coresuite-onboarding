import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiFieldError } from '@/api/api-field-error'
import { leaveCompany } from '@/api/leave-company-api'
import { MembersApiError } from '@/api/members-api-error'
import { getAccessToken } from '@/auth/userManager'
import { mockApiResponse } from '@/test/render-app'
import { changeMemberRole, inviteMember, listMembers, removeMember, resendInvitation, revokeInvitation, setMemberSites } from './members-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const noLimit = { siteLimited: false, siteIds: [] }
const failure = async (call: () => Promise<unknown>) => (await call().then(() => undefined, (error: unknown) => error)) as MembersApiError

describe('members API errors', () => {
  it.each([
    ['list', () => listMembers()],
    ['invite', () => inviteMember('a@example.com', 'r', noLimit)],
    ['resend', () => resendInvitation('i')],
    ['revoke', () => revokeInvitation('i')],
    ['change role', () => changeMemberRole('u', 'r')],
    ['remove', () => removeMember('u')],
    ['limit to sites', () => setMemberSites('u', noLimit)],
    ['leave', () => leaveCompany()],
  ])('AC-33.21 %s throws a MembersApiError that carries the HTTP status', async (_name, call) => {
    mockApiResponse(404, { title: 'Not Found', status: 404 })

    const error = await failure(call)

    expect(error).toBeInstanceOf(ApiFieldError)
    expect(error).toBeInstanceOf(MembersApiError)
    expect(error.status).toBe(404)
  })

  it('AC-33.2 maps the readable detail of a 502 under `status`', async () => {
    mockApiResponse(502, { title: 'Bad Gateway', status: 502, detail: 'The invitation email could not be sent. Try again later.' })

    const error = await failure(() => inviteMember('a@example.com', 'r', noLimit))

    expect(error.status).toBe(502)
    expect(error.fieldErrors).toEqual({ status: ['The invitation email could not be sent. Try again later.'] })
  })

  it('AC-33.3 keeps the 409 under `errors.email`', async () => {
    mockApiResponse(409, { title: 'Conflict', status: 409, errors: { email: ['Already a member'] } })

    expect((await failure(() => inviteMember('a@example.com', 'r', noLimit))).fieldErrors).toEqual({ email: ['Already a member'] })
  })

  it('AC-33.2 falls back to the title when a 502 has no detail', async () => {
    mockApiResponse(502, { title: 'Bad Gateway', status: 502 })

    expect((await failure(() => resendInvitation('i'))).message).toBe('Bad Gateway')
  })
})
