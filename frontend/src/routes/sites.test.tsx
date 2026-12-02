import { screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

it('renders the Sites page at /sites', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockSignedInApi()

  renderApp('/sites')

  expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
  expect(await screen.findByText('No active sites')).toBeTruthy()
})
