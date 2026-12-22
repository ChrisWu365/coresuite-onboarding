import { api } from '@/api/client'
import { PlatformApiError } from '@/api/platform-api-error'
import type { components } from '@/api/schema'

export type TenantListItem = components['schemas']['TenantListItem']
export type TenantDetail = components['schemas']['TenantDetail']
export type TenantStatus = components['schemas']['TenantStatus']
export type OwnerState = components['schemas']['OwnerState']

export const companiesKey = ['platform', 'companies'] as const
export const companyKey = (id: string) => [...companiesKey, id] as const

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

/** 409 `owner_exists` once the company has an Owner, or when it is suspended or expired; 502 when the email could not be sent (nothing is saved). */
export async function inviteOwner(id: string, email: string): Promise<TenantDetail> {
  const { data, error, response } = await api.POST('/api/platform/tenants/{id}/owner-invitation', { ...at(id), body: { email } })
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
