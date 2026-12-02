import { screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { adminUser, mockApiResponse, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

it('redirects / to /sites', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockApiResponse(200, adminUser)

  const router = renderApp('/')

  expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
  expect(router.state.location.pathname).toBe('/sites')
})
