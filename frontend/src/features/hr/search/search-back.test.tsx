import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { renderInBrowser } from '@/test/render-in-browser'
import { openBox, pressShortcut, serveSearch, sidebarButton, typeIn } from '@/test/search'

vi.mock('@/auth/userManager')

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))

const box = () => screen.queryByRole('dialog', { name: 'Search' })
const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 50)))

describe('a move in the history while the box is open', () => {
  it('closes the box and gives the focus to the page when what had it is gone', async () => {
    serveSearch()
    const router = renderApp('/app/sites')
    await screen.findByRole('heading', { level: 1, name: 'Sites' })
    await act(() => router.navigate({ to: '/app/employees' }))
    await screen.findByRole('searchbox')
    // The shortcut does nothing from a field, so something else of the page has the focus.
    const origin = within(screen.getByRole('main')).getAllByRole('button')[0]!
    origin.focus()
    pressShortcut()
    await screen.findByRole('dialog', { name: 'Search' })

    act(() => router.history.back())

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/sites'))
    await waitFor(() => expect(box()).toBeNull())
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('main')))
  })

  it('AC-59.18 asks over the box about an unsaved form: Keep editing leaves it usable, Discard changes closes it', async () => {
    serveSearch()
    window.history.replaceState(null, '', '/app/sites')
    const router = renderInBrowser('/app/sites')
    await screen.findByRole('heading', { level: 1, name: 'Sites' })
    await act(() => router.navigate({ to: '/app/email-templates/$key', params: { key: 'Invitation' } }))
    const subject = await screen.findByLabelText<HTMLInputElement>('Subject')
    fireEvent.change(subject, { target: { value: 'Welcome aboard' } })
    const button = await sidebarButton()
    const { field } = await openBox()

    act(() => window.history.back())
    const first = await screen.findByRole('alertdialog')
    fireEvent.click(within(first).getByRole('button', { name: 'Keep editing' }))

    await waitFor(() => expect(screen.queryByRole('alertdialog')).toBeNull())
    await settle()
    expect(subject.value).toBe('Welcome aboard')
    expect(box()).not.toBeNull()
    await waitFor(() => expect(document.activeElement).toBe(field))
    typeIn(field, 'mia')
    expect(await screen.findByRole('option', { name: /Mia Chen/ })).toBeTruthy()

    act(() => window.history.back())
    fireEvent.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Discard changes' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/sites'))
    await waitFor(() => expect(box()).toBeNull())
    expect(screen.queryByRole('alertdialog')).toBeNull()
    await waitFor(() => expect(document.activeElement).toBe(button))
    expect(document.body.style.pointerEvents).not.toBe('none')
    router.history.destroy()
  })
})
