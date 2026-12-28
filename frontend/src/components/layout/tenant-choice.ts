import type { TenantSummary } from '@/api/me-api'
import { takeCompanyParam } from './company-param'
import { loadHome } from './page-load'

const tabKey = 'coresuite.company'
const browserKey = 'coresuite.company.last'

// Storage can throw (private mode, blocked cookies): nothing is remembered, so a switch has no effect (it is a page load that reads the choice back) and every load starts from the default company.
function read(storage: () => Storage, key: string): string | null {
  try {
    return storage().getItem(key)
  } catch {
    return null
  }
}

function write(storage: () => Storage, key: string, value: string) {
  try {
    storage().setItem(key, value)
  } catch {
    // Not remembered.
  }
}

/**
 * The company used last: the one chosen in this tab, else the one used last in this browser (so a record opened in a new tab
 * is found), else the first by name that has access, else the first by name. A remembered id the user no longer belongs to
 * is ignored. It only reads, so the console can name the company behind "Back to" without opening it (AC-45.11).
 * `tenants` come sorted by name from the server.
 */
export function rememberedTenant(tenants: readonly TenantSummary[]): TenantSummary | undefined {
  for (const remembered of [read(() => sessionStorage, tabKey), read(() => localStorage, browserKey)]) {
    const found = remembered && tenants.find((tenant) => tenant.id === remembered)
    if (found) return found
  }
  return tenants.find((tenant) => tenant.hasAccess) ?? tenants[0]
}

/** The company to work in: the one `?company=<id>` asks for (once), else the one used last. */
export function chooseTenant(tenants: readonly TenantSummary[]): TenantSummary | undefined {
  // AC-33.8: `?company=<id>` wins once, like a switch; an id the user does not belong to is ignored.
  const requested = takeCompanyParam()
  const asked = requested ? tenants.find((tenant) => tenant.id === requested) : undefined
  if (asked) {
    rememberTenant(asked.id)
    return asked
  }
  return rememberedTenant(tenants)
}

/** Keeps the choice for this tab (it survives a reload) and for the browser (a new tab starts here). */
export function rememberTenant(id: string) {
  write(() => sessionStorage, tabKey, id)
  rememberTenantInBrowser(id)
}

/** The browser-wide choice alone: coming back to a tab must not undo a switch of this tab that is still loading. */
export function rememberTenantInBrowser(id: string) {
  write(() => localStorage, browserKey, id)
}

/** Switching is a full page load of the dashboard, so no cached data of the previous company remains. */
export function switchTenant(id: string) {
  rememberTenant(id)
  loadHome()
}
