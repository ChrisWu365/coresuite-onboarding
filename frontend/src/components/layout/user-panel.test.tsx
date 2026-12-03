import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { removeUser } from '@/auth/__mocks__/userManager'
import { getAccessToken, signIn, signOut } from '@/auth/userManager'
import { adminUser, mockApiResponse } from '@/test/render-app'
import { UserPanel } from './user-panel'

vi.mock('@/auth/userManager')

function renderPanel() {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <UserPanel />
    </QueryClientProvider>,
  )
}

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  vi.mocked(signOut).mockResolvedValue()
})

describe('UserPanel', () => {
  it('shows a loading state, then the email and roles', async () => {
    mockApiResponse(200, { ...adminUser, roles: ['Admin', 'Auditor'] })
    renderPanel()

    expect(screen.getByText('Loading…')).toBeTruthy()
    expect(await screen.findByText('admin@example.com')).toBeTruthy()
    expect(screen.getByText('Admin, Auditor')).toBeTruthy()
    expect(screen.queryByText('Loading…')).toBeNull()
  })

  it('shows the ProblemDetails title on a 403, without a sign-in link', async () => {
    mockApiResponse(403, { title: 'Forbidden', status: 403 })
    renderPanel()

    expect(await screen.findByText('Forbidden')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Sign in again' })).toBeNull()
  })

  it('falls back to a generic message when the error has no title', async () => {
    mockApiResponse(500, {})
    renderPanel()

    expect(await screen.findByText('Could not load the current user')).toBeTruthy()
  })

  it('shows the rejected-session message and a "Sign in again" link when a fresh token gets a 401', async () => {
    // The API client already redirected once for a 401, so this one must surface instead of looping.
    sessionStorage.setItem('coresuite.auth.redirected-after-401', '1')
    mockApiResponse(401)
    renderPanel()

    expect(await screen.findByText('Your session was rejected by the server.')).toBeTruthy()
    const link = screen.getByRole('link', { name: 'Sign in again' })
    expect(link.getAttribute('href')).toBe('/')
    expect(signIn).not.toHaveBeenCalled()
    expect(removeUser).toHaveBeenCalledOnce()
  })

  it('signs out when the sign-out button is clicked', async () => {
    mockApiResponse(200, adminUser)
    renderPanel()
    await screen.findByText('admin@example.com')

    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    expect(signOut).toHaveBeenCalledOnce()
  })
})
