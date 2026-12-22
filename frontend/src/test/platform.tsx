import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { expect, vi } from 'vitest'
import type { TenantSummary } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import type { OwnerState, TenantDetail, TenantListItem } from '@/features/hr/platform/platform-api'
import { alpha } from './company-access'
import { adminUser } from './render-app'

const none: OwnerState = { kind: 'None', email: null, expiresAt: null, expired: false }
const hasOwner: OwnerState = { kind: 'HasOwner', email: null, expiresAt: null, expired: false }
const pending = (over: Partial<OwnerState> = {}): OwnerState => ({ kind: 'Pending', email: 'aroha.parata@example.com', expiresAt: '2026-12-25T11:00:00Z', expired: false, ...over })
export const owners = { none, hasOwner, pending }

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
    ...over,
  }
}

export const harbour = company('t-harbour', 'Harbour Crew')
export const kauri = company('t-kauri', 'Kauri Crew', { status: 'Trial', expiresOn: '2027-03-15', createdAt: '2026-12-17T11:00:00Z', activeMembers: 0, owner: pending() })
export const summit = company('t-summit', 'Summit Staffing', { status: 'Suspended', activeMembers: 2 })
export const coastal = company('t-coastal', 'Coastal Hire', { status: 'Trial', hasAccess: false, expiresOn: '2026-12-15', activeMembers: 0, owner: none })
export const northside = company('t-north', 'Northside Labour', { status: 'PastDue', expiresOn: '2027-01-31', activeMembers: 3 })

type Reply = { status: number; body?: unknown }
export type PlatformCall = { method: string; path: string; body: unknown }

const asListItem = (c: TenantDetail): TenantListItem => ({ id: c.id, name: c.name, status: c.status, hasAccess: c.hasAccess, expiresOn: c.expiresOn, createdAt: c.createdAt, activeMembers: c.activeMembers, version: c.version })

// What the real server answers to a successful change: the company as it now is, with the next version.
function applied(current: TenantDetail, suffix: string, method: string, body: Record<string, unknown> | undefined): TenantDetail {
  const next = { ...current, version: Number(current.version) + 1 }
  if (suffix === '/name') return { ...next, name: String(body?.name) }
  if (suffix === '/expiry') return { ...next, expiresOn: (body?.expiresOn as string | null) ?? null }
  if (suffix === '/status') {
    const status = body?.status as TenantDetail['status']
    return { ...next, status, hasAccess: status !== 'Suspended', allowedStatuses: transitions[status] ?? [] }
  }
  if (suffix === '/owner-invitation' && method === 'DELETE') return { ...next, owner: none }
  if (suffix === '/owner-invitation') return { ...next, owner: pending({ email: String(body?.email) }) }
  return { ...next, owner: pending({ email: current.owner.email, expiresAt: '2026-12-29T11:00:00Z' }) }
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
}

/** The platform API of the fake server, with `me`. Writes change the stored company, so a second read shows them. */
export function servePlatform({ companies = [harbour, kauri, summit], writes = {}, platformAdmin = true, tenants = [alpha], list, one }: Options = {}) {
  const store = new Map(companies.map((c) => [c.id, c]))
  const calls: PlatformCall[] = []
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const url = new URL(request.url)
    const text = request.method === 'GET' ? '' : await request.clone().text()
    const body = text ? (JSON.parse(text) as Record<string, unknown>) : undefined
    const reply = (answer: Reply) =>
      new Response(answer.body === undefined ? null : JSON.stringify(answer.body), { status: answer.status, headers: { 'Content-Type': 'application/json' } })
    if (url.pathname === '/api/admin/me') return reply({ status: 200, body: { ...adminUser, tenants, isPlatformAdmin: platformAdmin } })
    if (!url.pathname.startsWith('/api/platform/tenants')) return reply({ status: 200, body: [] })
    calls.push({ method: request.method, path: url.pathname, body })
    const [id, ...rest] = url.pathname.slice('/api/platform/tenants'.length).split('/').filter(Boolean)
    const current = id ? store.get(id) : undefined
    if (request.method === 'GET') {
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
