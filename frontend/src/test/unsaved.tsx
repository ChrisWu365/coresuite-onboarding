import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { Link, Outlet, RouterProvider, createMemoryHistory, createRootRoute, createRoute, createRouter, type RouterHistory } from '@tanstack/react-router'
import { fireEvent, render, screen, within } from '@testing-library/react'
import type { ReactNode } from 'react'
import { UnsavedProvider } from '@/components/unsaved/unsaved-provider'

/** Renders `ui` as the page "/" under the unsaved-input guard, with a link to "/other" to leave it by. */
export function renderGuarded(ui: ReactNode, history: RouterHistory = createMemoryHistory({ initialEntries: ['/'] }), other: ReactNode = null) {
  const root = createRootRoute({
    component: () => (
      <UnsavedProvider>
        <Link to={'/other' as '/'}>Leave the page</Link>
        <Outlet />
      </UnsavedProvider>
    ),
  })
  const routeTree = root.addChildren([
    createRoute({ getParentRoute: () => root, path: '/', component: () => ui }),
    createRoute({
      getParentRoute: () => root,
      path: '/other',
      component: () => (
        <>
          <h1>Other page</h1>
          {other}
        </>
      ),
    }),
  ])
  const router = createRouter({ routeTree, history })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <RouterProvider router={router as never} />
    </QueryClientProvider>,
  )
  return router
}

/** The open "Discard changes?" question. */
export const question = async () => within(await screen.findByRole('alertdialog', { name: 'Discard changes?' }))
export const noQuestion = () => screen.queryByRole('alertdialog') === null
export const keepEditing = async () => fireEvent.click((await question()).getByRole('button', { name: 'Keep editing' }))
export const discard = async () => fireEvent.click((await question()).getByRole('button', { name: 'Discard changes' }))
