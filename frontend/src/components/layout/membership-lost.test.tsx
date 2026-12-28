import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { alpha, beta, openMenu, paths, refused, requests, resetScene, scene, serve } from '@/test/company-access'
import { renderApp } from '@/test/render-app'
import { loadHome } from './page-load'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

/** Alpha is open on /sites; then the membership is removed, and the next request (Employees) is refused as `tenant_forbidden`. */
async function loseMembership(afterwards: typeof scene.tenants) {
  serve()
  renderApp('/app/sites')
  await screen.findByRole('heading', { name: 'Sites' })
  scene.tenants = afterwards
  scene.other = (path) => (path === '/api/admin/employees' ? refused('tenant_forbidden') : { status: 200, body: emptyBody(path) })
  fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
}

describe('a member whose access to the open company was removed', () => {
  beforeEach(() => {
    scene.tenants = [alpha, beta]
    sessionStorage.setItem('coresuite.company', 't-alpha')
  })

  it('AC-33.23 replaces the page with "You no longer have access to <Company>" and says what was lost', async () => {
    await loseMembership([beta])

    const title = await screen.findByRole('heading', { name: 'You no longer have access to Alpha Ltd' })
    expect(screen.getByText('Anything you had not saved was lost.')).toBeTruthy()
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(document.activeElement).toBe(title)
    expect(loadHome).not.toHaveBeenCalled()
  })

  it('AC-33.23 offers the other companies in the header, and choosing one opens it afresh', async () => {
    await loseMembership([beta])
    await screen.findByRole('heading', { name: 'You no longer have access to Alpha Ltd' })

    const button = await screen.findByRole('button', { name: 'Switch workspace' })
    expect(button.textContent).toBe('Switch workspace') // what is read is what a voice user can say
    openMenu(button)
    const items = within(await screen.findByRole('menu')).getAllByRole('menuitemradio')
    expect(items.map((item) => [item.textContent, item.getAttribute('aria-checked')])).toEqual([['Beta Ltd', 'false']])
    fireEvent.click(items[0]!)

    expect(sessionStorage.getItem('coresuite.company')).toBe('t-beta')
    expect(loadHome).toHaveBeenCalledOnce()
  })

  it('AC-33.23 offers sign-out in the header', async () => {
    await loseMembership([beta])
    await screen.findByRole('heading', { name: 'You no longer have access to Alpha Ltd' })

    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))

    expect(signOut).toHaveBeenCalledOnce()
  })

  it('AC-33.23 shows the no-company page when no company is left, instead of an error', async () => {
    await loseMembership([])

    expect(await screen.findByText('You do not belong to a company yet.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
    expect(screen.queryByText(/You no longer have access/)).toBeNull()
  })

  it('AC-33.23 keeps the page when `me` still lists the company with access', async () => {
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.other = (path) => (path === '/api/admin/employees' ? refused('tenant_forbidden') : { status: 200, body: emptyBody(path) })
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
    await waitFor(() => expect(paths()).toContain('/api/admin/employees'))

    expect(screen.queryByText(/You no longer have access/)).toBeNull()
    expect(screen.getByRole('complementary')).toBeTruthy()
  })
})

describe('the invitation page opens CoreSuite with ?company=<id>', () => {
  afterEach(() => window.history.replaceState(null, '', '/'))

  it('AC-33.8 works in the company named in the address, then drops it from the address', async () => {
    scene.tenants = [alpha, beta]
    window.history.replaceState(null, '', '/?company=t-beta')
    serve()
    renderApp('/app/sites')

    await screen.findByRole('heading', { name: 'Sites' })
    await waitFor(() => expect(requests().some((request) => request.headers.get('X-Tenant-Id') === 't-beta')).toBe(true))
    expect(requests().some((request) => request.headers.get('X-Tenant-Id') === 't-alpha')).toBe(false)
    expect(window.location.search).toBe('')
    expect(sessionStorage.getItem('coresuite.company')).toBe('t-beta')
  })
})
