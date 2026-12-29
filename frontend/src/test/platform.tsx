import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { expect, vi } from 'vitest'
import type { TenantSummary } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import type { DeletedTenant, DeletionReason, OwnerState, PlatformMember, TenantDetail, TenantListItem } from '@/features/hr/platform/platform-api'
import { alpha } from './company-access'
import { adminUser } from './render-app'

const none: OwnerState = { kind: 'None', email: null, expiresAt: null, expired: false }
const hasOwner: OwnerState = { kind: 'HasOwner', email: null, expiresAt: null, expired: false }
const pending = (over: Partial<OwnerState> = {}): OwnerState => ({ kind: 'Pending', email: 'aroha.parata@example.com', expiresAt: '2026-12-25T11:00:00Z', expired: false, ...over })
export const owners = { none, hasOwner, pending }
/** An open replacement-owner invitation on a company that has owners (AC-34.18). */
export const replacement = (over: Partial<OwnerState> = {}): OwnerState => ({ ...hasOwner, email: 'dana.lee@example.com', expiresAt: '2026-12-29T11:00:00Z', ...over })

const member = (email: string, over: Partial<PlatformMember> = {}): PlatformMember => ({
  userId: `u-${email.split('@')[0]}`,
  email,
  roleName: 'Member',
  systemRole: null,
  twoFactorEnabled: true,
  isYou: false,
  ...over,
})
export const members: PlatformMember[] = [
  member('aroha.parata@example.com', { roleName: 'Owner' }),
  member('liam.chen@example.com', { twoFactorEnabled: false }),
  member('platform.admin@example.com', { roleName: 'Admin', isYou: true }),
]

const transitions: Record<string, TenantDetail['allowedStatuses']> = {
  Trial: ['Active', 'Suspended'],
  Active: ['PastDue', 'Suspended'],
  PastDue: ['Active', 'Suspended'],
  Suspended: ['Active'],
}

/** A company as the platform API returns it; `allowedStatuses` follows the state machine of the status unless a test sets it. */
export function company(id: string, name: string, over: Partial<TenantDetail> = {}): TenantDetail {
  const status = over.status ?? 'Active'
  return {
    id,
    name,
    status,
    hasAccess: status !== 'Suspended',
    expiresOn: null,
    createdAt: '2026-03-02T11:00:00Z',
    activeMembers: 5,
    version: 1,
    allowedStatuses: transitions[status] ?? [],
    owner: hasOwner,
    replyTo: null,
    deletion: null,
    canBeDeleted: true,
    ...over,
  }
}

/** A company whose deletion was asked for. */
export const leaving = (over: Partial<NonNullable<TenantDetail['deletion']>> = {}, company_: TenantDetail = company('t-summit', 'Summit Staffing')): TenantDetail => ({
  ...company_,
  status: 'Leaving',
  hasAccess: false,
  allowedStatuses: [],
  deletion: { requestedAt: '2026-12-29T11:00:00Z', dueAt: '2027-03-29T11:00:00Z', reason: 'CompanyAsked', onHold: false, ...over },
})

export const harbour = company('t-harbour', 'Harbour Crew')
export const kauri = company('t-kauri', 'Kauri Crew', { status: 'Trial', expiresOn: '2027-03-15', createdAt: '2026-12-17T11:00:00Z', activeMembers: 0, owner: pending() })
export const summit = company('t-summit', 'Summit Staffing', { status: 'Suspended', activeMembers: 2 })
export const coastal = company('t-coastal', 'Coastal Hire', { status: 'Trial', hasAccess: false, expiresOn: '2026-12-15', activeMembers: 0, owner: none })
export const northside = company('t-north', 'Northside Labour', { status: 'PastDue', expiresOn: '2027-01-31', activeMembers: 3 })

type Reply = { status: number; body?: unknown }
export type PlatformCall = { method: string; path: string; body: unknown }

const asListItem = (c: TenantDetail): TenantListItem => ({ id: c.id, name: c.name, status: c.status, hasAccess: c.hasAccess, expiresOn: c.expiresOn, createdAt: c.createdAt, activeMembers: c.activeMembers, version: c.version, deletionDueAt: c.deletion && !c.deletion.onHold ? c.deletion.dueAt : null, deletionOnHold: c.deletion?.onHold ?? false })

// What the real server answers to a successful change: the company as it now is, with the next version.
function applied(current: TenantDetail, suffix: string, method: string, body: Record<string, unknown> | undefined): TenantDetail {
  const next = { ...current, version: Number(current.version) + 1 }
  if (suffix === '/name') return { ...next, name: String(body?.name) }
  if (suffix === '/expiry') {
    const expiresOn = (body?.expiresOn as string | null) ?? null
    const open = next.status !== 'Suspended' && (expiresOn === null || expiresOn >= new Date().toISOString().slice(0, 10))
    return { ...next, expiresOn, hasAccess: open }
  }
  if (suffix === '/status') {
    const status = body?.status as TenantDetail['status']
    return { ...next, status, hasAccess: status !== 'Suspended', allowedStatuses: transitions[status] ?? [] }
  }
  if (suffix === '/reply-to') return { ...next, replyTo: (body?.replyTo as string | null) ?? null }
  // While the company has owners, an invitation is a replacement and the owners stay (AC-34.17).
  if (suffix === '/deletion') {
    const deletion = { requestedAt: '2026-12-29T11:00:00Z', dueAt: '2027-03-29T11:00:00Z', reason: body?.reason as DeletionReason, onHold: false }
    return { ...next, status: 'Leaving', hasAccess: false, allowedStatuses: [], deletion }
  }
  if (suffix === '/deletion/cancel') return { ...next, status: 'Active', hasAccess: true, allowedStatuses: transitions.Active!, deletion: null }
  const replaced = current.owner.kind === 'HasOwner'
  if (suffix === '/owner-invitation' && method === 'DELETE') return { ...next, owner: replaced ? hasOwner : none }
  if (suffix === '/owner-invitation') return { ...next, owner: { ...(replaced ? hasOwner : pending()), email: String(body?.email), expiresAt: '2026-12-25T11:00:00Z' } }
  return { ...next, owner: { ...current.owner, expiresAt: '2026-12-29T11:00:00Z', expired: false } }
}

type Options = {
  companies?: TenantDetail[]
  /** Replies by `<METHOD> <path>`; any other write is applied to the company as the server would. */
  writes?: Record<string, Reply>
  /** The `me` answer: whether the account holds the platform right, and its companies. */
  platformAdmin?: boolean
  tenants?: TenantSummary[]
  /** Replies of the two reads, to make them fail. */
  list?: Reply
  one?: Reply
  /** The company's members; a Reply makes the read fail. */
  members?: PlatformMember[] | Reply
  /** The deleted companies; a Reply makes the read fail. */
  deleted?: DeletedTenant[] | Reply
}

/** The platform API of the fake server, with `me`. Writes change the stored company, so a second read shows them. */
export function servePlatform({ companies = [harbour, kauri, summit], writes = {}, platformAdmin = true, tenants = [alpha], list, one, members: memberList = members, deleted = [] }: Options = {}) {
  const store = new Map(companies.map((c) => [c.id, c]))
  const calls: PlatformCall[] = []
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  // `me` follows the store: a change to one of the administrator's own companies shows in the next answer.
  const asNow = (tenant: TenantSummary): TenantSummary => {
    const stored = store.get(tenant.id)
    return stored ? { ...tenant, name: stored.name, status: stored.status, hasAccess: stored.hasAccess } : tenant
  }
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const url = new URL(request.url)
    const text = request.method === 'GET' ? '' : await request.clone().text()
    const body = text ? (JSON.parse(text) as Record<string, unknown>) : undefined
    const reply = (answer: Reply) =>
      new Response(answer.body === undefined ? null : JSON.stringify(answer.body), { status: answer.status, headers: { 'Content-Type': 'application/json' } })
    if (url.pathname === '/api/admin/me') return reply({ status: 200, body: { ...adminUser, tenants: tenants.map(asNow), isPlatformAdmin: platformAdmin } })
    if (url.pathname === '/api/platform/tenant-deletions') return reply(Array.isArray(deleted) ? { status: 200, body: deleted } : deleted)
    if (!url.pathname.startsWith('/api/platform/tenants')) return reply({ status: 200, body: [] })
    calls.push({ method: request.method, path: url.pathname, body })
    const [id, ...rest] = url.pathname.slice('/api/platform/tenants'.length).split('/').filter(Boolean)
    const current = id ? store.get(id) : undefined
    if (request.method === 'GET') {
      if (rest[0] === 'members') return reply(Array.isArray(memberList) ? { status: 200, body: memberList } : memberList)
      if (!id) return reply(list ?? { status: 200, body: [...store.values()].map(asListItem) })
      return reply(one ?? (current ? { status: 200, body: current } : { status: 404, body: { title: 'Not Found', status: 404 } }))
    }
    const scripted = writes[`${request.method} ${url.pathname}`]
    if (scripted) return reply(scripted)
    if (!id) {
      const created = company('t-new', String(body?.name), { status: body?.status as TenantDetail['status'], expiresOn: (body?.expiresOn as string | null) ?? null, activeMembers: 0, owner: none })
      store.set(created.id, created)
      return reply({ status: 201, body: created })
    }
    if (!current) return reply({ status: 404, body: { title: 'Not Found', status: 404 } })
    if (rest[0] === 'members') return reply({ status: 204 })
    const next = applied(current, `/${rest.join('/')}`.replace(/\/$/, ''), request.method, body)
    store.set(id, next)
    return reply({ status: 200, body: next })
  })
  return { calls, writes: () => calls.filter((call) => call.method !== 'GET'), store }
}

export const refusal = (status: number, reason: string, errors?: Record<string, string[]>): Reply => ({
  status,
  body: { title: 'Request failed', status, reason, ...(errors && { errors }) },
})
export const fieldProblem = (errors: Record<string, string[]>): Reply => ({ status: 400, body: { title: 'One or more validation errors occurred.', status: 400, errors } })

/** Clicks the page button and returns the dialog it opens. */
export async function openDialog(button: string | RegExp, name: string | RegExp) {
  fireEvent.click(await screen.findByRole('button', { name: button }))
  return within(await screen.findByRole('dialog', { name }))
}

export async function dialogClosed() {
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
}
