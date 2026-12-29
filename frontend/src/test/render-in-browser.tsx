import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createBrowserHistory, createRouter } from '@tanstack/react-router'
import { render } from '@testing-library/react'
import { routerDefaults } from '@/components/layout/router-defaults'
import { routeTree } from '@/routeTree.gen'

/** `renderApp` on the browser's own history, which is what asks the guard about Back. Destroy the history after the test. */
export function renderInBrowser(path: string) {
  window.history.replaceState(null, '', path)
  const history = createBrowserHistory()
  const router = createRouter({ routeTree, history, ...routerDefaults })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}
