import { fireEvent, screen, within } from '@testing-library/react'
import type { Employee } from '@/api/employees-list-api'
import type { Site } from '@/api/sites-list-api'
import type { components } from '@/api/schema'
import { hsDocumentOf } from '@/features/hr/hs-documents/hs-document-fixtures'
import { employeeDetailOf } from './employees'
import { people } from './employee-list'
import { emptyBody, employeePage } from './paged'
import { mockApi } from './render-app'
import { sensitiveReply } from './sensitive'
import { depot, yard } from './sites'

export type Result = components['schemas']['BulkResult']
export type Outcome = components['schemas']['BulkOutcome']
type Reply = { status: number; body?: unknown }
type Post = { path: string; body: Record<string, unknown> }

export const result = (done: number, others: [string | null, Outcome][] = [], emailCount = done): Result => ({
  doneCount: done,
  emailCount,
  people: [
    ...Array.from({ length: done }, (_, i) => ({ employeeId: `d-${i}`, fullName: `Done ${i + 1}`, outcome: 'Done' as const })),
    ...others.map(([fullName, outcome], i) => ({ employeeId: `o-${i}`, fullName, outcome })),
  ],
})

/** The list, the choices and the four bulk endpoints. Change the fields to make the next request answer differently. */
export function serveBulk(employees: Employee[] = people(3)) {
  const server = {
    employees,
    sites: [depot, yard] as Site[],
    documents: [
      hsDocumentOf({ id: 'h-1', title: 'Site safety rules', isMandatory: true }),
      hsDocumentOf({ id: 'h-2', title: 'Working at height', isMandatory: false }),
      hsDocumentOf({ id: 'h-3', title: 'Old rules', isActive: false }),
    ],
    sitesReply: undefined as Reply | undefined,
    documentsReply: undefined as Reply | undefined,
    idsReply: undefined as Reply | undefined,
    /** Answers a bulk POST; 'offline' makes the request fail like a lost connection. */
    post: ((): Reply | 'offline' => ({ status: 200, body: result(3) })) as (post: Post) => Reply | 'offline',
    posts: [] as Post[],
    gets: [] as string[],
  }
  mockApi((method, url, body) => {
    if (method === 'POST') {
      const post = { path: url.pathname, body: body as Record<string, unknown> }
      server.posts.push(post)
      const reply = server.post(post)
      if (reply === 'offline') throw new TypeError('Failed to fetch')
      return reply
    }
    server.gets.push(url.pathname + url.search)
    if (url.pathname === '/api/admin/sites') return server.sitesReply ?? { status: 200, body: server.sites.filter((s) => s.isActive) }
    if (url.pathname === '/api/admin/hs-documents') return server.documentsReply ?? { status: 200, body: server.documents }
    if (url.pathname === '/api/admin/employees/ids') {
      const ids = server.employees.map((e) => e.id)
      return server.idsReply ?? { status: 200, body: { ids: ids.slice(0, 500), totalCount: ids.length } }
    }
    if (url.pathname === '/api/admin/employees') return { status: 200, body: employeePage(server.employees, url) }
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    const id = /^\/api\/admin\/employees\/([^/]+)$/.exec(url.pathname)?.[1]
    const found = server.employees.find((e) => e.id === id)
    if (found) return { status: 200, body: employeeDetailOf(found) }
    return { status: 200, body: emptyBody(url.pathname) }
  })
  return server
}

export const headerBox = () => screen.getByRole<HTMLInputElement>('checkbox', { name: 'Select everyone on this page' })
export const rowBox = (name: string) => screen.getByRole<HTMLInputElement>('checkbox', { name: `Select ${name}` })
export const region = () => screen.queryByRole('region', { name: 'Selection' })
export const bar = () => within(screen.getByRole('region', { name: 'Selection' }))
export const dialog = () => within(screen.getByRole('dialog'))
export const press = (name: string | RegExp) => fireEvent.click(dialog().getByRole('button', { name }))

/** Waits for the list, ticks the whole page and opens an action from the bar. */
export async function openAction(name: string) {
  await screen.findByText('Person 001')
  fireEvent.click(headerBox())
  fireEvent.click(bar().getByRole('button', { name }))
}
