import { screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, mockSignedInApi, renderApp } from '@/test/render-app'
import { depot } from '@/test/sites'

vi.mock('@/auth/userManager')

it('renders the Sites page at /sites', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockSignedInApi()

  renderApp('/app/sites')

  expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
  expect(await screen.findByText('No active sites')).toBeTruthy()
})

it('renders the Sites page at /sites/ (trailing slash)', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockSignedInApi()

  renderApp('/app/sites/')

  expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
})

it('renders the site detail page at /sites/<id>, not the list', async () => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockApi((_method, url) => {
    if (url.pathname === `/api/admin/sites/${depot.id}`) return { status: 200, body: depot }
    return { status: 200, body: [] }
  })

  renderApp(`/app/sites/${depot.id}`)

  expect(await screen.findByRole('heading', { name: depot.name })).toBeTruthy()
  expect(await screen.findByRole('region', { name: 'Assignments' })).toBeTruthy()
  expect(screen.queryByRole('heading', { name: 'Sites' })).toBeNull()
})
