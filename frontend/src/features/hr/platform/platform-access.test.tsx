import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signOut } from '@/auth/userManager'
import { loadHome } from '@/components/layout/page-load'
import { alpha, beta, expired, paths, requests, suspended } from '@/test/company-access'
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

  it('AC-34.25 works for an administrator who belongs to no company, with sign out and no way back', async () => {
    servePlatform({ tenants: [] })
    renderApp('/platform')

    expect(await screen.findByRole('heading', { name: 'Companies' })).toBeTruthy()
    expect(screen.getByText('Platform')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^Back to/ })).toBeNull()
    expect(screen.queryByText(/You do not belong to a company/)).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(signOut).toHaveBeenCalledOnce()
  })

  it.each([
    ['suspended', suspended],
    ['expired', expired],
  ])('AC-34.25 works when the only company is %s: the tenant gate does not block it and there is no way back', async (_name, company) => {
    servePlatform({ tenants: [company] })
    renderApp('/platform')

    expect(await screen.findByRole('heading', { name: 'Companies' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^Back to/ })).toBeNull()
    expect(screen.queryByRole('heading', { name: /Access for/ })).toBeNull()
  })

  it('AC-34.25 offers "Back to" the company the administrator can open, which loads that company\'s home', async () => {
    servePlatform({ tenants: [suspended, beta, alpha] })
    renderApp('/platform')

    fireEvent.click(await screen.findByRole('button', { name: 'Back to Beta Ltd' }))

    expect(loadHome).toHaveBeenCalledOnce()
    expect(localStorage.getItem('coresuite.company.last')).toBe('t-beta')
  })

  it('AC-34.25 puts the platform pages outside the company shell: no sidebar and the company is never asked for', async () => {
    servePlatform()
    renderApp('/platform')

    await screen.findByRole('heading', { name: 'Companies' })
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(requests().some((request) => request.headers.get('X-Tenant-Id'))).toBe(false)
  })

  it('AC-34.25 shows the Platform item in the company menu to a platform administrator only', async () => {
    servePlatform()
    renderApp('/sites')
    const main = await screen.findByRole('navigation', { name: 'Main' })
    const item = await within(main).findByRole('link', { name: 'Platform' })
    expect(item.getAttribute('href')).toBe('/platform')
  })

  it('AC-34.3 leaves the Platform item out of the company menu for everyone else', async () => {
    servePlatform({ platformAdmin: false })
    renderApp('/sites')

    const main = await screen.findByRole('navigation', { name: 'Main' })
    await within(main).findByRole('link', { name: 'Sites' })
    await waitFor(() => expect(paths()).toContain('/api/admin/me'))
    expect(within(main).queryByRole('link', { name: 'Platform' })).toBeNull()
  })
})
