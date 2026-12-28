import { fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant, type TenantSummary } from '@/api/me-api'
import { alpha, beta, meCalls, paths, refused, requests, resetScene, scene, serve } from '@/test/company-access'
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

describe('access lost while a page is open', () => {
  async function openAndLose(reason: string, afterwards: TenantSummary) {
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.tenants = [afterwards]
    scene.other = (path) => (path === '/api/admin/employees' ? refused(reason) : { status: 200, body: emptyBody(path) })
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
  }

  it('AC-37.10 replaces the page with the blocked page and says what was lost', async () => {
    await openAndLose('tenant_suspended', { ...alpha, status: 'Suspended', hasAccess: false })

    expect(await screen.findByRole('heading', { name: 'Access for Alpha Ltd is suspended' })).toBeTruthy()
    expect(screen.getByText('Anything you had not saved was lost.')).toBeTruthy()
    expect(screen.queryByRole('complementary')).toBeNull()
  })

  it('AC-37.10 says expired for tenant_expired', async () => {
    await openAndLose('tenant_expired', { ...alpha, hasAccess: false })

    expect(await screen.findByRole('heading', { name: 'Access for Alpha Ltd has expired' })).toBeTruthy()
  })

  it('AC-37.10 asks me once however many requests fail together', async () => {
    serve()
    renderApp('/app/employees')
    await screen.findByRole('heading', { name: 'Employees' })
    const before = meCalls()
    scene.tenants = [{ ...alpha, status: 'Suspended', hasAccess: false }]
    scene.other = () => refused('tenant_suspended')

    fireEvent.click(screen.getByRole('link', { name: /^Candidates/ }))
    await screen.findByRole('heading', { name: 'Access for Alpha Ltd is suspended' })

    expect(meCalls() - before).toBe(1)
  })

  it('AC-37.10 shows the blocked page although me cannot be asked again', async () => {
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.meReply = () => ({ status: 500, body: { title: 'Boom' } })
    scene.other = (path) => (path === '/api/admin/employees' ? refused('tenant_suspended') : { status: 200, body: emptyBody(path) })
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))

    expect(await screen.findByRole('heading', { name: 'Access for Alpha Ltd is suspended' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Check again' })).toBeTruthy()
  })

  it('AC-37.10 keeps the page, and does not ask again for the next failure, when me says there is access', async () => {
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.other = (path) => (path === '/api/admin/employees' || path === '/api/admin/candidates' ? refused('tenant_suspended') : { status: 200, body: emptyBody(path) })
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
    await waitFor(() => expect(meCalls()).toBe(2))
    fireEvent.click(screen.getByRole('link', { name: /^Candidates/ }))
    await waitFor(() => expect(paths()).toContain('/api/admin/candidates'))

    expect(meCalls()).toBe(2)
    expect(screen.queryByText(/Access for/)).toBeNull()
    expect(screen.getByRole('complementary')).toBeTruthy()
  })

  it('AC-37.10 moves focus to the title of the blocked page that replaced the open page', async () => {
    await openAndLose('tenant_suspended', { ...alpha, status: 'Suspended', hasAccess: false })

    const title = await screen.findByRole('heading', { name: 'Access for Alpha Ltd is suspended' })

    expect(document.activeElement).toBe(title)
  })
})

describe('a company that disappears from the list while its page is open', () => {
  const sentWithBeta = () => requests().filter((request) => request.headers.get('X-Tenant-Id') === 't-beta')

  it('AC-29.31 loads the app afresh after "Check again" and never falls back to another company in place', async () => {
    scene.tenants = [alpha, beta]
    sessionStorage.setItem('coresuite.company', 't-alpha')
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.tenants = [{ ...alpha, status: 'Suspended', hasAccess: false }, beta]
    scene.other = () => refused('tenant_suspended')
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))
    fireEvent.click(await screen.findByRole('button', { name: 'Check again' }))
    scene.tenants = [beta]

    await waitFor(() => expect(loadHome).toHaveBeenCalledOnce())

    expect(screen.queryByRole('complementary')).toBeNull()
    expect(sentWithBeta()).toEqual([])
  })

  it('AC-29.31 loads the app afresh after a refused request that finds the company gone', async () => {
    scene.tenants = [alpha, beta]
    sessionStorage.setItem('coresuite.company', 't-alpha')
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })
    scene.tenants = [beta]
    scene.other = (path) => (path === '/api/admin/employees' ? refused('tenant_suspended') : { status: 200, body: emptyBody(path) })
    fireEvent.click(screen.getByRole('link', { name: /^Employees/ }))

    await waitFor(() => expect(loadHome).toHaveBeenCalledOnce())

    expect(screen.queryByRole('complementary')).toBeNull()
    expect(sentWithBeta()).toEqual([])
  })
})
