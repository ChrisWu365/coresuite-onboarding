import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { expect } from 'vitest'
import type { Invitation, Member, MemberRole, MembersList } from '@/features/hr/members/members-api'
import { adminUser, mockApi } from './render-app'

export const roles: MemberRole[] = [
  { id: 'r-owner', name: 'Owner', assignable: true, limitable: false, siteLimitPermissions: [] },
  { id: 'r-admin', name: 'Admin', assignable: true, limitable: true, siteLimitPermissions: ['employees.read', 'sites.read', 'hs.read', 'hs.manage'] },
  { id: 'r-member', name: 'Member', assignable: true, limitable: true, siteLimitPermissions: ['employees.read', 'sites.read', 'hs.read'] },
]

export const sites = [
  { id: 's-harbour', name: 'Harbour Yard', isActive: true },
  { id: 's-north', name: 'North Depot', isActive: true },
  { id: 's-mill', name: 'Old Mill', isActive: false },
]

const member = (userId: string, email: string, role: string, over: Partial<Member> = {}): Member => ({
  userId,
  email,
  roleId: `r-${role.toLowerCase()}`,
  roleName: role,
  isOwner: role === 'Owner',
  since: '2026-03-03T01:00:00Z',
  isYou: false,
  changeable: true,
  siteLimited: false,
  siteIds: [],
  limitable: role !== 'Owner' && !over.isYou,
  ...over,
})

export const me = member('u-me', adminUser.email, 'Owner', { isYou: true })
export const sam = member('u-sam', 'sam.rivera@example.com', 'Owner')
export const priya = member('u-priya', 'priya.nair@example.com', 'Admin', { since: '2026-05-12T01:00:00Z' })
export const jo = member('u-jo', 'jo.tane@example.com', 'Member')

const invitation = (id: string, email: string, role: string, over: Partial<Invitation> = {}): Invitation => ({
  id,
  email,
  roleId: `r-${role.toLowerCase()}`,
  roleName: role,
  invitedByEmail: adminUser.email,
  expiresAt: '2026-12-23T01:00:00Z',
  expired: false,
  siteLimited: false,
  siteIds: [],
  ...over,
})

export const mia = invitation('i-mia', 'mia.chen@example.com', 'Member', { expired: true, expiresAt: '2026-12-10T01:00:00Z' })
export const ravi = invitation('i-ravi', 'ravi.shah@example.com', 'Owner', { invitedByEmail: sam.email })
export const alex = invitation('i-alex', 'alex.kim@example.com', 'Admin')

type Reply = { status: number; body?: unknown }
export type MembersCall = { method: string; path: string; body: unknown }

/**
 * The members API of the fake server. `list` is served on every GET; a write is answered by `writes[<METHOD> <path>]` (default:
 * success with an empty body, which is what the page needs from a 204 and ignores from the others).
 */
export function serveMembers(list: Partial<MembersList> = {}, writes: Record<string, Reply> = {}) {
  const calls: MembersCall[] = []
  const body: MembersList = { members: [me, sam, priya, jo], invitations: [mia, ravi, alex], roles, sites, ...list }
  mockApi((method, url, sent) => {
    if (!url.pathname.startsWith('/api/admin/members')) return { status: 200, body: [] }
    calls.push({ method, path: url.pathname, body: sent })
    if (method === 'GET') return { status: 200, body }
    return writes[`${method} ${url.pathname}`] ?? { status: method === 'DELETE' ? 204 : 200, body: method === 'DELETE' ? undefined : {} }
  })
  return { calls, writes: () => calls.filter((call) => call.method !== 'GET') }
}

/** The row of a table that holds `text` (an email address). */
export const rowOf = (text: string) => within(screen.getByRole('row', { name: new RegExp('^' + text.replaceAll('.', '\\.')) }))

export async function openDialog(button: string | RegExp, name: string) {
  fireEvent.click(await screen.findByRole('button', { name: button }))
  return within(await screen.findByRole('dialog', { name }))
}

export const problem = (status: number, errors: Record<string, string[]>) => ({ status, body: { title: 'Request failed', status, errors } })
export const forbidden = (reason: string) => ({ status: 403, body: { title: 'Forbidden', status: 403, reason } })

export async function dialogClosed() {
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
}
