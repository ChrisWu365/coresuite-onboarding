import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  mockSignedInApi()
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('router defaults', () => {
  it('AC-21.11 AC-01.29 shows an error page with Retry and Go home when a route fails, and Retry recovers', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined)
    vi.mocked(getAccessToken).mockRejectedValueOnce(new Error('boom'))
    renderApp('/app/sites')

    expect((await screen.findByRole('alert')).textContent).toMatch(/Something went wrong/)
    expect(screen.getByRole('link', { name: 'Go home' }).getAttribute('href')).toBe('/app')

    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
  })

  it('AC-21.11 AC-01.30 shows "Page not found" with a link home for an unknown URL', async () => {
    renderApp('/no/such/page')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Go home' }).getAttribute('href')).toBe('/app')
  })
})
