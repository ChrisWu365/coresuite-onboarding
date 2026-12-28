import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { alpha, paths } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { mockSignedInApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('the company workspace', () => {
  it('AC-45.1 has the dashboard at /app inside the company sidebar, whose links are all under /app', async () => {
    mockSignedInApi()
    renderApp('/app')

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
    const links = within(screen.getByRole('navigation', { name: 'Main' })).getAllByRole('link')
    expect(links.filter((link) => !/^\/app(\/|$)/.test(link.getAttribute('href') ?? ''))).toEqual([])
    expect(screen.getByRole('link', { name: 'Dashboard' }).getAttribute('aria-current')).toBe('page')
  })

  it('AC-45.4 shows "Page not found", not the refusal, inside the shell for an unknown URL under /app', async () => {
    mockSignedInApi()
    renderApp('/app/sites/s-1/nothing/here')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'You do not have access to this page.' })).toBeNull()
    expect(screen.getByRole('complementary')).toBeTruthy()
  })
})

describe('the platform console', () => {
  it.each(['/platform', '/Platform/t-harbour'])('AC-45.3 refuses %s without the platform right, asks for nothing and links to /app', async (url) => {
    servePlatform({ platformAdmin: false, tenants: [alpha] })
    renderApp(url)

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Go to CoreSuite' }).getAttribute('href')).toBe('/app')
    expect(paths().filter((path) => path.startsWith('/api/platform'))).toEqual([])
    expect(screen.queryByRole('complementary')).toBeNull()
  })
})
