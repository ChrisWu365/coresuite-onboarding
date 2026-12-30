import type { Employee } from '@/api/employees-list-api'
import type { Site } from '@/api/sites-list-api'
import type { EmployeeDetail } from '@/features/hr/employees/employees-api'
import { emptyBody, employeePage } from './paged'
import { mockApi } from './render-app'
import { isShowCall, sensitiveReply } from './sensitive'

export const noor: Employee = {
  id: '55555555-5555-4555-8555-555555555555',
  fullName: 'Noor Khan',
  email: 'noor@example.com',
  positionTitle: 'Chef',
  lifecycleStatus: 'OnboardingInProgress',
  startDate: '2026-12-03',
  createdAt: '2026-12-02T23:30:00Z',
  activeSites: [],
}
export const omar: Employee = {
  id: '66666666-6666-4666-8666-666666666666',
  fullName: 'Omar Said',
  email: 'omar@example.com',
  positionTitle: 'Cleaner',
  lifecycleStatus: 'OnboardingInProgress',
  startDate: null,
  createdAt: '2026-11-30T00:00:00Z',
  activeSites: [],
}

type Call = { method: string; path: string; query: string }

/**
 * Serves the employee list like the real API (a page object, filtered and counted on the server), the choices, details
 * by id and the site list for the site selects (not recorded in `calls`).
 */
export function serveEmployees(employees: Employee[], detailFor?: (id: string) => EmployeeDetail, sites: Site[] = []) {
  const calls: Call[] = []
  mockApi((method, url, body) => {
    if (url.pathname === '/api/admin/sites') return { status: 200, body: sites }
    calls.push({ method, path: url.pathname, query: url.search })
    const requestedId = /^\/api\/admin\/employees\/([^/]+)$/.exec(url.pathname)?.[1]
    if (requestedId === 'choices') return { status: 200, body: employees.filter((e) => e.lifecycleStatus !== 'Inactive') }
    if (requestedId && detailFor) return { status: 200, body: detailFor(requestedId) }
    // What the detail page loads beside the employee; the list of employees would crash it.
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (/^\/api\/admin\/employees\/[^/]+\//.test(url.pathname)) return { status: 200, body: [] }
    return { status: 200, body: employeePage(employees, url) }
  })
  /** The query strings of the list requests, oldest first (the shell's own requests are in `calls` too). */
  const lists = () => calls.filter((call) => call.path === '/api/admin/employees').map((call) => call.query)
  return { calls, lists }
}

export const detailId = noor.id

/** An employee detail as the API returns it; `over` sets the fields a test cares about. */
export function employeeDetailOf(over: Partial<EmployeeDetail> = {}): EmployeeDetail {
  return {
    ...noor,
    candidateId: '33333333-3333-4333-8333-333333333333',
    dateOfBirthMasked: '•• ••• 1990',
    phone: '021 555 0100',
    addressMasked: '•••, Auckland',
    emergencyContactName: 'Charles Babbage',
    emergencyContactPhone: '021 555 0199',
    emergencyContactRelationship: 'Friend',
    updatedAt: '2026-12-02T23:30:00Z',
    offboardingDate: null,
    endDate: null,
    offboardingNotes: null,
    documents: [],
    history: [],
    assignments: [],
    payroll: null,
    rehireOf: null,
    rehiredAs: null,
    withheld: [],
    contactFrom: null,
    version: 1,
    ...over,
  }
}

type WriteCall = Call & { body: unknown }
type Reply = { status: number; body?: unknown }

/**
 * Serves one employee's detail from mutable state; `write` answers PUT / POST (default: 200 with the
 * current detail), so a handler can call `set()` to model what the server did.
 */
export function serveEmployeeDetail(initial: EmployeeDetail, write: (call: WriteCall) => Reply = () => ({ status: 200 })) {
  let detail = initial
  const calls: WriteCall[] = []
  mockApi((method, url, body) => {
    const call = { method, path: url.pathname, query: url.search, body }
    calls.push(call)
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (method !== 'GET') {
      const reply = write(call)
      return reply.status === 200 && reply.body === undefined ? { status: 200, body: detail } : reply
    }
    // Only the employee itself is the detail; its nested lists (contracts, H&S acknowledgements) are empty arrays.
    return /^\/api\/admin\/employees\/[^/]+$/.test(url.pathname) ? { status: 200, body: detail } : { status: 200, body: emptyBody(url.pathname) }
  })
  return {
    calls,
    set: (next: EmployeeDetail) => {
      detail = next
    },
    writes: () => calls.filter((call) => call.method !== 'GET' && !isShowCall(call)),
  }
}
