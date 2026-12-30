import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { pressShortcut, serveSearch } from '@/test/search'

vi.mock('@/auth/userManager')
// The box's chunk cannot be fetched: offline, or a deploy replaced the hashed files under an open tab.
vi.mock('./search-dialog', () => {
  throw new Error('Failed to fetch dynamically imported module')
})

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))

describe('the box cannot be loaded', () => {
  it('AC-59.12 says so and leaves the page with its unsaved input', async () => {
    serveSearch()
    const router = renderApp('/app/email-templates/Invitation')
    const subject = await screen.findByLabelText<HTMLInputElement>('Subject')
    fireEvent.change(subject, { target: { value: 'Welcome aboard' } })
    // The fetch in the background has failed by now, and says nothing.
    await act(() => new Promise((resolve) => setTimeout(resolve, 100)))
    expect(screen.queryByRole('alert')).toBeNull()

    pressShortcut()

    expect((await screen.findByRole('alert')).textContent).toContain('The search could not be opened')
    expect(router.state.location.pathname).toBe('/app/email-templates/Invitation')
    expect(subject.value).toBe('Welcome aboard')
    fireEvent.click(screen.getByRole('button', { name: 'Dismiss' }))
    await waitFor(() => expect(screen.queryByRole('alert')).toBeNull())
  })
})
