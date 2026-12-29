import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { asRole, co, paths, refused, resetScene, scene, serve, switchButton } from '@/test/company-access'
import { emptyBody } from '@/test/paged'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

const leavingFields = { status: 'Leaving', hasAccess: false, deletionDueAt: '2027-03-29T11:00:00Z' } as const
const owner = co('t-alpha', 'Alpha Ltd', { ...leavingFields, permissions: ['company_data.export'] })
const member = asRole('Member', 't-alpha', 'Alpha Ltd', { ...leavingFields, permissions: [] })

beforeEach(() => {
  resetScene()
  scene.other = (path) => (path === '/api/admin/data-exports' ? { status: 200, body: { exports: [] } } : { status: 200, body: emptyBody(path) })
  serve()
})

const heading = () => screen.findByRole('heading', { name: 'Alpha Ltd is leaving CoreSuite', level: 1 })
const adminPaths = () => paths().filter((path) => path.startsWith('/api/admin/') && path !== '/api/admin/me')

describe('a leaving company', () => {
  it('AC-60.5 AC-60.6 gives whoever may export the export page and nothing else of the workspace', async () => {
    scene.tenants = [owner]
    renderApp('/app/candidates')
    await heading()
    expect(screen.getByText('All data is deleted on 30 Mar 2027')).toBeTruthy()
    expect(await screen.findByRole('button', { name: 'Export data' })).toBeTruthy()
    expect(await screen.findByText('No exports yet')).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Export data', level: 1 })).toBeNull()
    expect(screen.queryByRole('navigation', { name: 'Main' })).toBeNull()
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Check again' })).toBeTruthy()
    expect([...new Set(adminPaths())]).toEqual(['/api/admin/data-exports'])
  })

  it('AC-60.6 tells the other members the day and that an owner can export, and requests nothing', async () => {
    scene.tenants = [member]
    renderApp('/app')
    await heading()
    expect(screen.getByText(/All its data is deleted on 30 Mar 2027\. Until then an owner of your company can export it\./)).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Export data' })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Check again' }))
    expect(await screen.findByText('The company is still leaving. Checked just now.')).toBeTruthy()
    expect(adminPaths()).toEqual([])
  })

  it.each([
    ['owner', owner],
    ['member', member],
  ])('AC-60.22 says to the %s that the deletion is on hold, with no day', async (_, tenant) => {
    scene.tenants = [{ ...tenant, deletionDueAt: null, deletionOnHold: true }]
    renderApp('/app')
    await heading()
    expect(screen.getByText('The deletion is on hold')).toBeTruthy()
    expect(screen.queryByText(/deleted on/)).toBeNull()
  })

  it('AC-60.5 keeps the way to another company', async () => {
    scene.tenants = [member, co('t-beta', 'Beta Ltd')]
    sessionStorage.setItem('coresuite.company', 't-alpha')
    renderApp('/app')
    await heading()
    expect(await switchButton('Alpha Ltd')).toBeTruthy()
  })

  it('AC-60.5 replaces an open page when a request is refused because the company is leaving', async () => {
    let gone = false
    scene.other = (path) => {
      if (path === '/api/admin/data-exports') return { status: 200, body: { exports: [] } }
      if (!gone && path === '/api/admin/dashboard/overview') {
        gone = true
        scene.tenants = [owner]
        return refused('tenant_leaving')
      }
      return { status: 200, body: emptyBody(path) }
    }
    renderApp('/app')
    await heading()
    expect(screen.getByText('Anything you had not saved was lost.')).toBeTruthy()
  })
})
