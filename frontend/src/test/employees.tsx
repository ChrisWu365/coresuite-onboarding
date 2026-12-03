import type { Employee, EmployeeDetail } from '@/features/hr/employees/employees-api'
import { mockApi } from './render-app'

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

/** Serves the employee list like the real API (`?lifecycleStatus=` filters on the server) and details by id. */
export function serveEmployees(employees: Employee[], detailFor?: (id: string) => EmployeeDetail) {
  const calls: Call[] = []
  mockApi((method, url) => {
    calls.push({ method, path: url.pathname, query: url.search })
    const requestedId = /^\/api\/admin\/employees\/([^/]+)$/.exec(url.pathname)?.[1]
    if (requestedId && detailFor) return { status: 200, body: detailFor(requestedId) }
    const status = url.searchParams.get('lifecycleStatus')
    return { status: 200, body: employees.filter((e) => !status || e.lifecycleStatus === status) }
  })
  return { calls }
}

export const detailId = noor.id

/** An employee detail as the API returns it; `over` sets the fields a test cares about. */
export function employeeDetailOf(over: Partial<EmployeeDetail> = {}): EmployeeDetail {
  return {
    ...noor,
    candidateId: '33333333-3333-4333-8333-333333333333',
    dateOfBirth: '1990-04-02',
    phone: '021 555 0100',
    address: '1 Queen Street, Auckland',
    emergencyContactName: 'Charles Babbage',
    emergencyContactPhone: '021 555 0199',
    emergencyContactRelationship: 'Friend',
    updatedAt: '2026-12-02T23:30:00Z',
    documents: [],
    history: [],
    assignments: [],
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
    if (method !== 'GET') {
      const reply = write(call)
      return reply.status === 200 && reply.body === undefined ? { status: 200, body: detail } : reply
    }
    return url.pathname.startsWith('/api/admin/employees/') ? { status: 200, body: detail } : { status: 200, body: [] }
  })
  return {
    calls,
    set: (next: EmployeeDetail) => {
      detail = next
    },
    writes: () => calls.filter((call) => call.method !== 'GET'),
  }
}
