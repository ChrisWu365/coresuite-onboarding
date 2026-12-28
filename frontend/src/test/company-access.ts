import { fireEvent, screen, waitFor } from '@testing-library/react'
import { expect, vi } from 'vitest'
import type { TenantSummary } from '@/api/me-api'
import { getAccessToken, signOut } from '@/auth/userManager'
import { emptyBody } from '@/test/paged'
import { adminUser } from '@/test/render-app'
import { inRole, type SystemRole } from '@/test/roles'

/** Shared by the company-access specs (`components/layout/company-*.test.tsx`): the companies, and a fetch that answers /me from `scene`. */
export const co = (id: string, name: string, over: Partial<TenantSummary> = {}): TenantSummary => ({ id, name, status: 'Active', hasAccess: true, ...inRole('Owner'), ...over })
/** A company in which the user holds a system role (Owner is the default of `co`). */
export const asRole = (role: SystemRole, id = 't-alpha', name = 'Alpha Ltd', over: Partial<TenantSummary> = {}): TenantSummary => co(id, name, { ...inRole(role), ...over })
export const alpha = co('t-alpha', 'Alpha Ltd')
export const beta = co('t-beta', 'Beta Ltd')
export const suspended = co('t-susp', 'Summit Ltd', { status: 'Suspended', hasAccess: false })
export const expired = co('t-exp', 'Coastal Ltd', { status: 'Active', hasAccess: false })
export const pastDue = co('t-due', 'Dues Ltd', { status: 'PastDue' })

type Reply = { status: number; body?: unknown }
/** What the fake server says now: the companies in /me, an optional /me override, and every other path. */
export const scene: { tenants: TenantSummary[]; meReply: (() => Reply) | undefined; other: (path: string) => Reply } = {
  tenants: [],
  meReply: undefined,
  other: (path) => ({ status: 200, body: emptyBody(path) }),
}

export function resetScene() {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  vi.mocked(signOut).mockResolvedValue()
  scene.tenants = [alpha]
  scene.meReply = undefined
  scene.other = (path) => ({ status: 200, body: emptyBody(path) })
}

export function serve() {
  vi.mocked(fetch).mockImplementation((input) => {
    const path = new URL((input as Request).url).pathname
    const answer = path === '/api/admin/me' ? (scene.meReply?.() ?? { status: 200, body: { ...adminUser, tenants: scene.tenants } }) : scene.other(path)
    return Promise.resolve(
      new Response(answer.body === undefined ? null : JSON.stringify(answer.body), { status: answer.status, headers: { 'Content-Type': 'application/json' } }),
    )
  })
}

export const requests = () => vi.mocked(fetch).mock.calls.map((call) => call[0] as Request)
export const paths = () => requests().map((request) => new URL(request.url).pathname)
export const meCalls = () => paths().filter((p) => p === '/api/admin/me').length
export const refused = (reason: string) => ({ status: 403, body: { title: 'Forbidden', reason } })

/** The accessible name of the workspace menu's button. */
export const workspaceButton = (name: string) => `Workspace: ${name}. Switch workspace`

export const openMenu = (trigger: HTMLElement) => fireEvent.keyDown(trigger, { key: 'Enter' })
// The menu code is a lazy chunk: until it has loaded the same-looking button is a plain one.
export const switchButton = (name: string) =>
  waitFor(() => {
    const button = screen.getByRole('button', { name: workspaceButton(name) })
    expect(button.getAttribute('aria-haspopup')).toBe('menu')
    return button
  })

/** Opens the account menu at the bottom of the sidebar (of `scope`, when given) and returns the menu. */
export async function openAccountMenu(scope: Pick<typeof screen, 'getByRole'> = screen) {
  const trigger = await waitFor(() => {
    const button = scope.getByRole('button', { name: /^Account(:|$)/ })
    expect(button.getAttribute('aria-haspopup')).toBe('menu')
    return button
  })
  openMenu(trigger)
  return screen.findByRole('menu', { name: 'Account' })
}
