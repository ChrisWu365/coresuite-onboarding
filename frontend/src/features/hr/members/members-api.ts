import { api } from '@/api/client'
import { MembersApiError } from '@/api/members-api-error'
import type { components } from '@/api/schema'

export type MembersList = components['schemas']['MembersResponse']
export type Member = components['schemas']['MemberResponse']
export type Invitation = components['schemas']['InvitationResponse']
export type MemberRole = components['schemas']['MemberRoleResponse']
export type SiteChoice = components['schemas']['SiteChoice']
/** Whether a member sees only the people at some sites, and which. No sites with a limit means nobody. */
export type SiteLimit = components['schemas']['SetMemberSitesRequest']

/** The members, the open invitations and the roles the caller may give. */
export async function listMembers(): Promise<MembersList> {
  const { data, error, response } = await api.GET('/api/admin/members')
  if (data) return data
  throw new MembersApiError(error, response.status)
}

/** 409 under `errors.email` (already a member, or an invitation is open), 403 for a role above the caller, 502 when the email could not be sent. */
export async function inviteMember(email: string, roleId: string, limit: SiteLimit): Promise<Invitation> {
  const { data, error, response } = await api.POST('/api/admin/members/invitations', { body: { email, roleId, ...limit } })
  if (data) return data
  throw new MembersApiError(error, response.status)
}

/** 409 when the invitation was accepted or revoked meanwhile, 502 when the email could not be sent (the earlier link keeps working). */
export async function resendInvitation(id: string): Promise<Invitation> {
  const { data, error, response } = await api.POST('/api/admin/members/invitations/{id}/resend', { params: { path: { id } } })
  if (data) return data
  throw new MembersApiError(error, response.status)
}

/** 409 when the invitation was accepted or revoked meanwhile. */
export async function revokeInvitation(id: string): Promise<Invitation> {
  const { data, error, response } = await api.POST('/api/admin/members/invitations/{id}/revoke', { params: { path: { id } } })
  if (data) return data
  throw new MembersApiError(error, response.status)
}

/** 409 under `errors.status` when it would leave the company without an Owner. */
export async function changeMemberRole(userId: string, roleId: string): Promise<Member> {
  const { data, error, response } = await api.PUT('/api/admin/members/{userId}/role', { params: { path: { userId } }, body: { roleId } })
  if (data) return data
  throw new MembersApiError(error, response.status)
}

/** 409 under `errors.status` for the last Owner. */
export async function removeMember(userId: string): Promise<void> {
  const { error, response } = await api.DELETE('/api/admin/members/{userId}', { params: { path: { userId } } })
  if (!response.ok) throw new MembersApiError(error, response.status)
}

/** AC-55.1. 409 under `errors.status` for an Owner or oneself, 400 under `errors.siteIds` for an unknown site. */
export async function setMemberSites(userId: string, limit: SiteLimit): Promise<Member> {
  const { data, error, response } = await api.PUT('/api/admin/members/{userId}/sites', { params: { path: { userId } }, body: limit })
  if (data) return data
  throw new MembersApiError(error, response.status)
}
