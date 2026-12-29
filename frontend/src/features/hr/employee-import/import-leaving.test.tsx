import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createBrowserHistory, createRouter } from '@tanstack/react-router'
import { act, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken, signOut } from '@/auth/userManager'
import { routerDefaults } from '@/components/layout/router-defaults'
import { routeTree } from '@/routeTree.gen'
import { openAccountMenu } from '@/test/company-access'
import { chooseSpreadsheet, held, press, serveImport, type Reply } from '@/test/employee-import'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

let history: ReturnType<typeof createBrowserHistory> | undefined
afterEach(() => history?.destroy())

/** `renderApp` on the browser's own history, which is what asks the guard about Back. */
function renderInBrowser(path: string) {
  window.history.replaceState(null, '', path)
  history = createBrowserHistory()
  const router = createRouter({ routeTree, history, ...routerDefaults })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}

const cancel = () => press('Cancel')
const asked = async (name: string) => within(await screen.findByRole('alertdialog', { name }))

describe('import: leaving the page', () => {
  it('AC-54.24 asks before leaving with a chosen file that was not imported', async () => {
    serveImport()
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await screen.findByRole('button', { name: 'Import 2 people' })

    await cancel()

    fireEvent.click((await asked('Discard changes?')).getByRole('button', { name: 'Discard changes' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
  })

  it('AC-54.24 asks its own question while the import runs, and still refreshes the lists after the page was left', async () => {
    const answer = held<Reply>()
    serveImport({ run: () => answer.promise })
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await press('Import 2 people')
    await vi.waitFor(() => expect(screen.getByRole('status').textContent).toBe('Importing…'))

    // The buttons of the page are disabled while it imports; a link of the shell is how a member leaves.
    fireEvent.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Employees' }))

    const question = await asked('The import is still running')
    expect(question.getByText(/Either everyone is imported or nobody/)).toBeTruthy()
    expect(document.activeElement).toBe(question.getByRole('button', { name: 'Stay on this page' }))
    fireEvent.click(question.getByRole('button', { name: 'Leave' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
    expect(invalidate).not.toHaveBeenCalled()
    answer.release({ status: 200, body: { imported: 2, skipped: 0, sitesCreated: [] } })

    await vi.waitFor(() => expect(invalidate).toHaveBeenCalledWith({ queryKey: ['employees'] }))
  })

  const failed = (status: number) => ({ status, body: { title: 'x', errors: {} } })
  const outcomes = {
    success: { answer: () => ({ status: 200, body: { imported: 2, skipped: 0, sitesCreated: [] } }), shown: '2 people imported' },
    'a 503': { answer: () => failed(503), shown: 'CoreSuite is busy and nothing was imported. Try again.' },
    'a 409': { answer: () => failed(409), shown: 'The result has changed' },
    'a lost connection': { answer: () => Promise.reject(new TypeError('Failed to fetch')), shown: 'We could not confirm the import' },
  }
  const moves = {
    'a menu link': () => Promise.resolve(fireEvent.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Employees' }))),
    'browser Back': () => Promise.resolve(window.history.back()),
    'sign out': async () => {
      fireEvent.click(within(await openAccountMenu()).getByRole('menuitem', { name: 'Sign out' }))
    },
  }

  it.each([
    ['a menu link', 'success'],
    ['a menu link', 'a 503'],
    ['a menu link', 'a 409'],
    ['a menu link', 'a lost connection'],
    ['browser Back', 'success'],
    ['browser Back', 'a 503'],
    ['sign out', 'success'],
    ['sign out', 'a 503'],
  ] as const)('AC-54.24 a question open after %s closes without leaving when the import ends in %s', async (move, outcome) => {
    const answer = held<void>()
    serveImport({ run: () => answer.promise.then(() => outcomes[outcome].answer()) })
    const router = move === 'browser Back' ? renderInBrowser('/app/employees') : renderApp('/app/employees')
    await screen.findByRole('navigation', { name: 'Main' })
    await act(() => router.navigate({ to: '/app/employees/import' }))
    await chooseSpreadsheet()
    await press('Import 2 people')
    await vi.waitFor(() => expect(screen.getByRole('status').textContent).toBe('Importing…'))
    await moves[move]()
    await asked('The import is still running')

    await act(() => Promise.resolve(answer.release()))

    expect(await screen.findByText(outcomes[outcome].shown)).toBeTruthy()
    await vi.waitFor(() => expect(screen.queryByRole('alertdialog')).toBeNull())
    expect(router.state.location.pathname).toBe('/app/employees/import')
    expect(signOut).not.toHaveBeenCalled()
    await vi.waitFor(() => expect(document.activeElement?.textContent).toContain(outcomes[outcome].shown))

    // Leaving afterwards works: at once after a saved import, with the usual question while the file is still unsaved.
    await moves['a menu link']()
    if (outcome !== 'success') fireEvent.click((await asked('Discard changes?')).getByRole('button', { name: 'Discard changes' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
  })

  it('does not ask after a finished import', async () => {
    serveImport()
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await press('Import 2 people')

    fireEvent.click(await screen.findByRole('link', { name: 'Open employees' }))

    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
    expect(screen.queryByRole('alertdialog')).toBeNull()
  })
})
