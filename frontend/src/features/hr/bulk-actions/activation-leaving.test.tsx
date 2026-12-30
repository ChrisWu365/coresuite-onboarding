import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createMemoryHistory, createRouter } from '@tanstack/react-router'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { StrictMode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { answer, dialog, held, openActivation, openActivationOfAll, press, readyPeople, serveActivation } from '@/test/activation'
import { renderInBrowser } from '@/test/render-in-browser'
import { routerDefaults } from '@/components/layout/router-defaults'
import { routeTree } from '@/routeTree.gen'

vi.mock('@/auth/userManager')

let history: { destroy: () => void } | undefined
afterEach(() => history?.destroy())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function openPage() {
  const router = renderInBrowser('/app')
  history = router.history
  await screen.findByRole('navigation', { name: 'Main' })
  await act(() => router.navigate({ to: '/app/candidates' }))
  await screen.findByText('Ready 001')
  return router
}

/** The POST requests made so far. */
const sent = () => vi.mocked(fetch).mock.calls.map(([input]) => input as Request).filter((request) => request.method === 'POST')

/** Selects all 60 and holds the second part back. */
async function runInto(server: ReturnType<typeof serveActivation>) {
  await openActivationOfAll(60)
  const second = held<ReturnType<typeof answer>>()
  let parts = 0
  server.post = (post) => (++parts === 1 ? answer(post.candidateIds) : second.promise)
  press('Activate 60 people')
  await waitFor(() => expect(dialog().getByRole('status').textContent).toBe('25 of 60 done'))
  // The second part is on its way.
  await waitFor(() => expect(sent()).toHaveLength(3))
  return second
}

describe('leaving the activation', () => {
  it('AC-62.12 asks before Back leaves a run; Leave sends no more and drops those activated from the selection', async () => {
    const server = serveActivation(readyPeople(60))
    const router = await openPage()
    const second = await runInto(server)

    act(() => window.history.back())
    const question = await screen.findByRole('alertdialog', { name: 'The activation is still running' })
    expect(question.textContent).toContain('the rest do not follow')
    fireEvent.click(screen.getByRole('button', { name: 'Leave' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/app'))
    const held = sent().at(-1)!
    await waitFor(() => expect(held.signal.aborted).toBe(true))
    await act(() => Promise.resolve(second.release(answer(server.posts.at(-1)!.candidateIds))))
    // The check and two parts: the third (10 people) is never sent.
    expect(server.posts).toHaveLength(3)

    await act(() => router.navigate({ to: '/app/candidates' }))
    expect((await screen.findByRole('region', { name: 'Selection' })).textContent).toContain('35 people selected')
  })

  it('AC-62.12 asks too when Back changes only the tab, and stays on "Stay on this page"', async () => {
    const server = serveActivation(readyPeople(60))
    const router = await openPage()
    fireEvent.click(screen.getByRole('button', { name: /^Needs you/ }))
    await waitFor(() => expect(router.state.location.search).toEqual({ tab: 'needs-you' }))
    await runInto(server)

    act(() => window.history.back())
    fireEvent.click(await screen.findByRole('button', { name: 'Stay on this page' }))
    await waitFor(() => expect(screen.queryByRole('alertdialog')).toBeNull())
    expect(router.state.location.search).toEqual({ tab: 'needs-you' })
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('AC-62.12 moves the focus into the dialog when the run ends under the unanswered question', async () => {
    const server = serveActivation()
    await openPage()
    await openActivation()
    await dialog().findByRole('button', { name: 'Activate 3 people' })
    const reply = held<ReturnType<typeof answer>>()
    server.post = () => reply.promise
    press('Activate 3 people')
    // The question remembers "Stop" as the place to return to, and the end of the run takes that button away.
    const stop = await dialog().findByRole('button', { name: 'Stop' })
    act(() => stop.focus())
    act(() => window.history.back())
    await screen.findByRole('alertdialog', { name: 'The activation is still running' })

    await act(() => Promise.resolve(reply.release(answer(server.posts.at(-1)!.candidateIds))))
    await waitFor(() => expect(screen.queryByRole('alertdialog')).toBeNull())
    expect(stop.isConnected).toBe(false)
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('dialog').querySelector('[data-outcome]')))
  })

  it('AC-62.3 closes the dialog on Back when nothing runs, also when only the tab changes', async () => {
    serveActivation()
    const router = await openPage()
    fireEvent.click(screen.getByRole('button', { name: /^Needs you/ }))
    await waitFor(() => expect(router.state.location.search).toEqual({ tab: 'needs-you' }))
    await openActivation()
    await dialog().findByRole('button', { name: 'Activate 3 people' })

    act(() => window.history.back())
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(router.state.location.search).toEqual({})
    expect(screen.queryByRole('alertdialog')).toBeNull()
  })

  it('AC-62.13 the double effects of StrictMode send one check, abort nothing and drop nobody', async () => {
    const server = serveActivation()
    const router = createRouter({ routeTree, history: createMemoryHistory({ initialEntries: ['/app/candidates'] }), ...routerDefaults })
    render(
      <StrictMode>
        <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
          <RouterProvider router={router} />
        </QueryClientProvider>
      </StrictMode>,
    )
    await openActivation()
    await dialog().findByRole('button', { name: 'Activate 3 people' })
    expect(server.posts).toHaveLength(1)
    expect(sent()[0]!.signal.aborted).toBe(false)
    for (const name of ['Ready 001', 'Ready 002', 'Ready 003']) {
      expect(screen.getByRole<HTMLInputElement>('checkbox', { name: `Select ${name}`, hidden: true }).checked).toBe(true)
    }
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Done' })
    expect(server.posts).toHaveLength(2)
  })
})
