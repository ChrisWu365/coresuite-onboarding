import { api } from '@/api/client'
import { PlatformApiError } from '@/api/platform-api-error'
import type { components } from '@/api/schema'

export type TenantListItem = components['schemas']['TenantListItem']
export type TenantDetail = components['schemas']['TenantDetail']
export type TenantStatus = components['schemas']['TenantStatus']
export type OwnerState = components['schemas']['OwnerState']
export type PlatformMember = components['schemas']['PlatformMember']
export type DeletedTenant = components['schemas']['DeletedTenant']
export type DeletionReason = components['schemas']['TenantDeletionReason']

export const companiesKey = ['platform', 'companies'] as const
export const companyKey = (id: string) => [...companiesKey, id] as const
export const membersKey = (id: string) => [...companyKey(id), 'members'] as const
export const deletedCompaniesKey = ['platform', 'deleted-companies'] as const

/** The path of every call carries the company's id; `version` is the one the page loaded, so a second administrator's change is a 409 `tenant_stale`. */
const at = (id: string) => ({ params: { path: { id } } })

export async function listCompanies(): Promise<TenantListItem[]> {
  const { data, error, response } = await api.GET('/api/platform/tenants')
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

export async function getCompany(id: string): Promise<TenantDetail> {
  const { data, error, response } = await api.GET('/api/platform/tenants/{id}', at(id))
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 400 under `errors.name` (empty, or in use ignoring case) or `errors.expiresOn` (before today in New Zealand). */
export async function createCompany(name: string, status: 'Trial' | 'Active', expiresOn: string | null): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants', { body: { name, status, expiresOn } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 400 under `errors.name`. */
export async function renameCompany(id: string, name: string, version: number | string): Promise<TenantDetail> {
  const { data, error, response } = await api.PUT('/api/platform/tenants/{id}/name', { ...at(id), body: { name, version } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 400 under `errors.reason` (required for Suspended), 409 for a change the state machine does not allow. */
export async function changeCompanyStatus(id: string, status: TenantStatus, reason: string | null, version: number | string): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants/{id}/status', { ...at(id), body: { status, reason, version } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** `null` clears the last day. 400 under `errors.expiresOn` for a day before today in New Zealand. */
export async function changeCompanyExpiry(id: string, expiresOn: string | null, version: number | string): Promise<TenantDetail> {
  const { data, error, response } = await api.PUT('/api/platform/tenants/{id}/expiry', { ...at(id), body: { expiresOn, version } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/**
 * The first owner (no reason) or, while the company has owners, a replacement (`reason` required: 400 under `errors.reason`).
 * 409 when the company is suspended or expired, the address is already a member or an owner invitation is open; 502 when the email could not be sent (nothing is saved).
 */
export async function inviteOwner(id: string, email: string, reason?: string): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants/{id}/owner-invitation', { ...at(id), body: { email, reason } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 502 keeps the earlier link working. */
export async function resendOwnerInvitation(id: string): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants/{id}/owner-invitation/resend', at(id))
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

export async function revokeOwnerInvitation(id: string): Promise<TenantDetail> {
  const { data, error, response } = await api.DELETE('/api/platform/tenants/{id}/owner-invitation', at(id))
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

export async function listMembers(id: string): Promise<PlatformMember[]> {
  const { data, error, response } = await api.GET('/api/platform/tenants/{id}/members', at(id))
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 204. 400 under `errors.reason`; 404 for someone who is not a member; 409 `reset_own_account` or `two_factor_not_set_up`. */
export async function resetMemberTwoFactor(id: string, userId: string, reason: string): Promise<void> {
  const { error, response } = await api.POST('/api/platform/tenants/{id}/members/{userId}/two-factor-reset', { params: { path: { id, userId } }, body: { reason } })
  if (!response.ok) throw new PlatformApiError(error, response.status)
}

/** `null` clears the address. 400 under `errors.replyTo`; 409 `tenant_stale` for an old version. */
export async function changeReplyTo(id: string, replyTo: string | null, version: number | string): Promise<TenantDetail> {
  const { data, error, response } = await api.PUT('/api/platform/tenants/{id}/reply-to', { ...at(id), body: { replyTo, version } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 400 under `errors.companyName` / `errors.code` / `errors.reason`; 409 `tenant_stale`, `tenant_leaving`, `first_company` or `account_locked`. */
export async function scheduleDeletion(id: string, request: { companyName: string; reason: DeletionReason; code: string; version: number | string }): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants/{id}/deletion', { ...at(id), body: request })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** 404 once the company is deleted; 409 `tenant_stale` or `not_leaving`. */
export async function cancelDeletion(id: string, version: number | string): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants/{id}/deletion/cancel', { ...at(id), body: { version } })
  if (data) return data
  throw new PlatformApiError(error, response.status)
}

/** AC-60.18: the proofs, newest first. */
export async function listDeletedCompanies(): Promise<DeletedTenant[]> {
  const { data, error, response } = await api.GET('/api/platform/tenant-deletions')
  if (data) return data
  throw new PlatformApiError(error, response.status)
}
