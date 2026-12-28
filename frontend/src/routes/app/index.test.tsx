import { screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

it('AC-45.1 shows the dashboard at /app, marked in the sidebar', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockSignedInApi()

  const router = renderApp('/app')

  expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
  expect(router.state.location.pathname).toBe('/app')
  expect(screen.getByRole('link', { name: 'Dashboard' }).getAttribute('aria-current')).toBe('page')
})
