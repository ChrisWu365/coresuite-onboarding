import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createMemoryHistory, createRouter } from '@tanstack/react-router'
import { render } from '@testing-library/react'
import { vi } from 'vitest'
import { routeTree } from '@/routeTree.gen'

/** Renders the real route tree at `path`, the way main.tsx does, on an in-memory history. */
export function renderApp(path: string) {
  const router = createRouter({
    routeTree,
    history: createMemoryHistory({ initialEntries: [path] }),
  })
  render(
    <QueryClientProvider client={new QueryClient()}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}

/** Makes every API call answer with the given status and JSON body (a fresh Response per call). */
export function mockApiResponse(status: number, body?: unknown) {
  vi.mocked(fetch).mockImplementation(async () =>
    body === undefined
      ? new Response(null, { status })
      : new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }),
  )
}

export const adminUser = { userId: '7f0c1f0e-0000-4000-8000-000000000001', email: 'admin@example.com', roles: ['Admin'] }
