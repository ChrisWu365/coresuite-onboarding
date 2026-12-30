import { fireEvent, screen, within } from '@testing-library/react'
import { vi } from 'vitest'
import type { SearchResponse } from '@/features/hr/search/search-api'
import { emptyBody } from './paged'
import { adminUser } from './render-app'
import { currentRole } from './roles'
import { templateOf } from './email-templates'

export const miaId = '11111111-1111-4111-8111-111111111111'
export const anaId = '22222222-2222-4222-8222-222222222222'
export const yardId = '33333333-3333-4333-8333-333333333333'

const one = <T>(items: T[], current = items.length, past = 0) => ({ items, current, past })

/** An answer of every area with no match, with `over` on top. */
export function found(over: Partial<SearchResponse> = {}): SearchResponse {
  return { employees: one([]), candidates: one([]), sites: one([]), hsDocuments: one([]), contractTemplates: one([]), ...over }
}

export const mia = { id: miaId, fullName: 'Mia Chen', positionTitle: 'Forklift driver', lifecycleStatus: 'Active' as const }
export const ana = { id: anaId, fullName: 'Ana Reid', positionTitle: 'Truck driver', status: 'PendingReview' as const }
export const yard = { id: yardId, name: 'Harbour Yard', address: '12 Quay Street', isActive: true }

export const twoResults = () => found({ employees: one([mia]), candidates: one([ana]) })

export type SearchRequest = {
  text: string
  signal: AbortSignal
  reply: (body: SearchResponse, status?: number) => void
}

type Server = {
  /** The answer at once, or `undefined` to leave the request open (`requests[n].reply` answers it). */
  answer: (text: string) => SearchResponse | undefined
  status: number
  version: string
  permissions: string[] | undefined
  siteLimited: boolean
}

const json = (status: number, body: unknown, version: string) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json', 'X-Access-Version': version } })

/** The api of the search tests: `me` in the role of `signInAs`, empty lists, and a search the test controls. */
export function serveSearch() {
  const requests: SearchRequest[] = []
  const server: Server = { answer: () => twoResults(), status: 200, version: 'v1', permissions: undefined, siteLimited: false }
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const url = new URL(request.url)
    if (url.pathname === '/api/admin/me') {
      const role = currentRole()
      const tenants = adminUser.tenants.map((tenant) => ({
        ...tenant,
        ...role,
        ...(server.permissions && { permissions: server.permissions }),
        ...(server.siteLimited && { siteLimited: true, siteCount: 0 }),
        accessVersion: server.version,
      }))
      return json(200, { ...adminUser, tenants }, server.version)
    }
    if (url.pathname === '/api/admin/search') {
      const text = url.searchParams.get('search') ?? ''
      return new Promise<Response>((resolve) => {
        const reply = (body: SearchResponse, status = 200) => resolve(json(status, body, server.version))
        requests.push({ text, signal: request.signal, reply })
        const now = server.answer(text)
        if (now) reply(now, server.status)
      })
    }
    if (url.pathname.startsWith('/api/admin/email-templates/')) return json(200, templateOf(), server.version)
    return json(200, emptyBody(url.pathname), server.version)
  })
  return { server, requests }
}

/** The button of the full sidebar (the phone bar has one too; CSS shows one of them). */
export const sidebarButton = async () => within(await screen.findByRole('complementary')).findByRole('button', { name: 'Search' })

export const pressShortcut = (target: Element = document.body, over: KeyboardEventInit = {}) => fireEvent.keyDown(target, { key: '/', ctrlKey: true, ...over })

export async function openBox() {
  fireEvent.click(await sidebarButton())
  const dialog = await screen.findByRole('dialog', { name: 'Search' })
  const field = within(dialog).getByRole<HTMLInputElement>('combobox')
  return { dialog, field, box: within(dialog) }
}

export const typeIn = (field: HTMLElement, value: string) => fireEvent.change(field, { target: { value } })
export const key = (field: HTMLElement, name: string, over: KeyboardEventInit = {}) => fireEvent.keyDown(field, { key: name, ...over })
