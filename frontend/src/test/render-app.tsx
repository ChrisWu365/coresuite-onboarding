import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createMemoryHistory, createRouter } from '@tanstack/react-router'
import { render } from '@testing-library/react'
import { vi } from 'vitest'
import { routerDefaults } from '@/components/layout/router-defaults'
import { routeTree } from '@/routeTree.gen'
import { emptyBody } from './paged'
import { currentRole, inRole } from './roles'

/** Renders the real route tree at `path`, the way main.tsx does, on an in-memory history. */
export function renderApp(path: string, client = new QueryClient({ defaultOptions: { queries: { retry: false } } })) {
  const router = createRouter({
    routeTree,
    history: createMemoryHistory({ initialEntries: [path] }),
    ...routerDefaults,
  })
  render(
    <QueryClientProvider client={client}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}

/** Makes every API call answer with the given status and JSON body (a fresh Response per call). */
export function mockApiResponse(status: number, body?: unknown) {
  vi.mocked(fetch).mockImplementation(() =>
    Promise.resolve(
      body === undefined
        ? new Response(null, { status })
        : new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }),
    ),
  )
}

export const adminUser = {
  userId: '7f0c1f0e-0000-4000-8000-000000000001',
  email: 'admin@example.com',
  // AC-31.17: the existing journeys run as the Owner of the company.
  tenants: [{ id: '3b9f6a52-0000-4000-8000-0000000000a1', name: 'Acme Ltd', status: 'Active' as const, hasAccess: true, ...inRole('Owner') }],
}

/** What `me` answers with: the test user in the role set by `signInAs` (Owner unless a test chose another). */
const meBody = () => ({ ...adminUser, tenants: adminUser.tenants.map((tenant) => ({ ...tenant, ...currentRole() })) })

// JSON bodies are parsed; a multipart body becomes `{ <text field>: value, file: <file name> }` (jsdom
// cannot parse multipart through Request.formData); an empty body is undefined.
async function readBody(request: Request): Promise<unknown> {
  const text = await request.clone().text()
  if (request.headers.get('Content-Type')?.startsWith('multipart/form-data')) {
    const fields: Record<string, string> = {}
    for (const part of text.split(/\r\n--/)) {
      const name = /name="([^"]+)"/.exec(part)?.[1]
      const fileName = /filename="([^"]*)"/.exec(part)?.[1]
      const value = part.split('\r\n\r\n')[1]
      if (name) fields[name] = fileName ?? value ?? ''
    }
    return fields
  }
  return text ? (JSON.parse(text) as unknown) : undefined
}

type ApiReply = { status: number; body?: unknown }

/**
 * Routes API calls through `reply` (method, URL and parsed JSON body of each request). GET /api/admin/me,
 * which the shell always calls, answers with `adminUser` so page tests only describe their own endpoints.
 */
export function mockApi(reply: (method: string, url: URL, body: unknown) => ApiReply) {
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const url = new URL(request.url)
    const body = request.method === 'GET' ? undefined : await readBody(request)
    const answer = url.pathname === '/api/admin/me' ? { status: 200, body: meBody() } : reply(request.method, url, body)
    return new Response(answer.body === undefined ? null : JSON.stringify(answer.body), {
      status: answer.status,
      headers: { 'Content-Type': 'application/json' },
    })
  })
}

/** A signed-in admin whose site list is empty: enough for tests that only need the Sites page to render. */
export function mockSignedInApi() {
  mockApi((_method, url) => ({ status: 200, body: emptyBody(url.pathname) }))
}

/** The user is known and every other call stays unanswered: a page that has started to load and never finishes. */
export function mockUnansweredApi() {
  vi.mocked(fetch).mockImplementation((input) =>
    new URL((input as Request).url).pathname === '/api/admin/me'
      ? Promise.resolve(new Response(JSON.stringify(meBody()), { status: 200, headers: { 'Content-Type': 'application/json' } }))
      : new Promise(() => undefined),
  )
}
