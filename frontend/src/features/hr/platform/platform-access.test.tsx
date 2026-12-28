import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signOut } from '@/auth/userManager'
import { loadHome } from '@/components/layout/page-load'
import { alpha, beta, expired, openAccountMenu, paths, requests, suspended } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')
vi.mock('@/components/layout/page-load')

beforeEach(() => {
  vi.mocked(signOut).mockResolvedValue()
})

const platformRequests = () => paths().filter((path) => path.startsWith('/api/platform'))

describe('platform shell and access', () => {
  it('AC-34.3 refuses an account without the platform right and asks for nothing from the platform API', async () => {
    servePlatform({ platformAdmin: false })
    renderApp('/platform')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(platformRequests()).toEqual([])
    expect(screen.queryByRole('heading', { name: 'Companies' })).toBeNull()
  })

  it('AC-34.3 refuses a company page the same way', async () => {
    servePlatform({ platformAdmin: false })
    renderApp('/platform/t-harbour')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(platformRequests()).toEqual([])
  })

  it('AC-34.25 AC-45.14 works for an administrator who belongs to no company, with sign out and no way back', async () => {
    servePlatform({ tenants: [] })
    renderApp('/platform')

    expect(await screen.findByRole('heading', { name: 'Companies' })).toBeTruthy()
    expect(screen.getByText('Platform')).toBeTruthy()
    expect(screen.queryByRole('link', { name: /^Back to/ })).toBeNull()
    expect(screen.queryByRole('heading', { name: /You do not belong to a company/ })).toBeNull()
    fireEvent.click(within(await openAccountMenu()).getByRole('menuitem', { name: 'Sign out' }))
    expect(signOut).toHaveBeenCalledOnce()
  })

  it.each([
    ['suspended', suspended, 'Back to Summit Ltd'],
    ['expired', expired, 'Back to Coastal Ltd'],
  ])('AC-34.25 AC-45.11 works when the only company is %s: the tenant gate does not block the console, which still names it', async (_name, company, back) => {
    servePlatform({ tenants: [company] })
    renderApp('/platform')

    expect(await screen.findByRole('heading', { name: 'Companies' })).toBeTruthy()
    expect(screen.getByRole('link', { name: back }).getAttribute('href')).toBe('/app')
    expect(screen.queryByRole('heading', { name: /Access for/ })).toBeNull()
  })

  it('AC-45.11 offers "Back to" the company the administrator can open, when none was used yet', async () => {
    servePlatform({ tenants: [suspended, beta, alpha] })
    renderApp('/platform')

    fireEvent.click(await screen.findByRole('link', { name: 'Back to Beta Ltd' }))

    expect(await screen.findByRole('navigation', { name: 'Main' })).toBeTruthy()
    expect(localStorage.getItem('coresuite.company.last')).toBe('t-beta')
    expect(loadHome).not.toHaveBeenCalled()
  })

  it('AC-34.25 puts the platform pages outside the company workspace: no company navigation and the company is never asked for', async () => {
    servePlatform()
    renderApp('/platform')

    await screen.findByRole('heading', { name: 'Companies' })
    expect(screen.queryByRole('navigation', { name: 'Main' })).toBeNull()
    expect(requests().some((request) => request.headers.get('X-Tenant-Id'))).toBe(false)
  })
})
