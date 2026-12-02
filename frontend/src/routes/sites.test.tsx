import { screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { adminUser, mockApiResponse, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

it('shows the placeholder until site management ships', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockApiResponse(200, adminUser)

  renderApp('/sites')

  expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
  expect(screen.getByText('Site management is coming soon')).toBeTruthy()
  expect(screen.getByText(/You are signed in\./)).toBeTruthy()
})
