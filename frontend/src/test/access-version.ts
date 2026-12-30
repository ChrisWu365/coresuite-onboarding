import { vi } from 'vitest'
import { noor, omar } from './employees'
import { employeePage } from './paged'
import { adminUser } from './render-app'
import { inRole, permissionsOf, siteLimitedPermissions } from './roles'
import { depot } from './sites'

// What the server holds right now. `header` differs from `version` only for an answer that is behind, or a server that disagrees.
type Server = { version: string; header: string | undefined; limited: boolean; admin: boolean; meFails: boolean; hidden: boolean }

const json = (status: number, body: unknown, version?: string) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json', ...(version && { 'X-Access-Version': version }) } })

function meBody(server: Server) {
  const role = inRole('Admin', server.limited ? siteLimitedPermissions : permissionsOf[server.admin ? 'Admin' : 'Member'])
  const limit = { siteLimited: server.limited, siteCount: server.limited ? 1 : 0, accessVersion: server.version }
  return { ...adminUser, tenants: adminUser.tenants.map((tenant) => ({ ...tenant, ...role, ...limit })) }
}

/** An API whose answers name the server's access version. Change the fields to make the next request answer differently. */
export function serveAccess() {
  const server: Server = { version: 'v1', header: undefined, limited: false, admin: true, meFails: false, hidden: false }
  const calls: string[] = []
  vi.mocked(fetch).mockImplementation(async (input) => {
    const url = new URL((input as Request).url)
    calls.push(url.pathname)
    // As over a network: an answer never arrives before the screen has drawn what was cleared.
    await new Promise((resolve) => setTimeout(resolve, 5))
    if (url.pathname === '/api/admin/me') return server.meFails ? json(500, {}) : json(200, meBody(server))
    const version = server.header ?? server.version
    if (url.pathname === '/api/admin/employees') return json(200, employeePage(server.hidden ? [omar] : [noor, omar], url), version)
    if (url.pathname === '/api/admin/sites') return json(200, [depot], version)
    if (url.pathname === `/api/admin/sites/${depot.id}`) return json(200, depot, version)
    return json(200, [], version)
  })
  const count = (path: string) => calls.filter((call) => call === path).length
  return { server, count, meReads: () => count('/api/admin/me') }
}
