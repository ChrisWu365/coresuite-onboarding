import { screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { asRole, pastDue, paths, resetScene, scene, serve } from '@/test/company-access'
import { renderApp } from '@/test/render-app'
import { inRole } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

const menu = () => within(screen.getByRole('navigation', { name: 'Main' }))
const linkNames = () => menu().getAllByRole('link').map((link) => link.textContent)
// A custom role of slice 35: the name is free, the permissions are whatever it was given.
const customRole = (permissions: Parameters<typeof inRole>[1]) => ({ ...asRole('Member'), ...inRole('Member', permissions), role: 'Rostering' })

describe('menu and pages follow the role', () => {
  it('AC-31.15 shows a Member every area it can read', async () => {
    scene.tenants = [asRole('Member')]
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })

    expect(linkNames()).toEqual(['Dashboard', 'Candidates', 'Employees', 'Sites', 'Contract templates', 'H&S documents', 'Email templates', 'Email log'])
  })

  it('AC-31.15 drops the items a role cannot read, and the heading of a group with no item left', async () => {
    scene.tenants = [customRole(['emails.read'])]
    serve()
    renderApp('/app/email-templates')
    await screen.findByRole('heading', { name: 'Email templates' })

    expect(linkNames()).toEqual(['Dashboard', 'Email templates', 'Email log'])
    expect(menu().queryByText('Overview')).toBeNull()
    expect(menu().getByText('Documents & templates')).toBeTruthy()
    expect(menu().getByText('Settings')).toBeTruthy()
    expect(menu().queryByText('People')).toBeNull()
  })

  it('AC-31.15 shows only the dashboard when the role reads no area', async () => {
    scene.tenants = [customRole([])]
    serve()
    renderApp('/app/hs-documents')
    await screen.findByRole('heading', { name: 'You do not have access to this page.' })

    expect(linkNames()).toEqual(['Dashboard'])
    for (const heading of ['People', 'Documents & templates', 'Settings']) expect(menu().queryByText(heading)).toBeNull()
  })

  it.each([
    ['/app/hs-documents', '/api/admin/hs-documents'],
    ['/app/candidates', '/api/admin/candidates'],
    ['/app/employees/e-1', '/api/admin/employees/e-1'],
    ['/app/email-templates/Invitation', '/api/admin/email-templates/Invitation'],
    ['/APP/Candidates', '/api/admin/candidates'],
    ['/App/HS-Documents', '/api/admin/hs-documents'],
    ['/APP/EMPLOYEES/e-1', '/api/admin/employees/e-1'],
  ])('AC-31.15 opening %s by URL shows the page without access, inside the shell, and asks for no data', async (url, request) => {
    scene.tenants = [customRole(['sites.read'])]
    serve()
    renderApp(url)

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(screen.getByText('Your role at this company does not include it. Ask an owner if you need it.')).toBeTruthy()
    expect(screen.getByRole('complementary')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Go to the dashboard' }).getAttribute('href')).toBe('/app')
    expect(paths().filter((path) => path.startsWith(request))).toEqual([])
  })

  it('AC-31.15 an unknown URL stays open: the not-found page, not the page without access', async () => {
    scene.tenants = [customRole([])]
    serve()
    renderApp('/app/no-such-page')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'You do not have access to this page.' })).toBeNull()
  })

  it('AC-31.15 opens an area for a role that reads it', async () => {
    scene.tenants = [customRole(['sites.read'])]
    serve()
    renderApp('/app/sites')

    expect(await screen.findByRole('heading', { name: 'Sites' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'You do not have access to this page.' })).toBeNull()
  })
})

describe('the Members page follows members.read', () => {
  it.each(['Owner', 'Admin'] as const)('AC-33.15 shows %s a Members item under Settings', async (role) => {
    scene.tenants = [asRole(role)]
    serve()
    renderApp('/app/sites')
    await screen.findByRole('heading', { name: 'Sites' })

    expect(linkNames()).toContain('Members')
    // AC-35.1: only who holds `roles.manage` sees Roles, directly under Members.
    expect(menu().getByText('Settings').parentElement?.textContent).toBe(role === 'Owner' ? 'SettingsMembersRolesExport dataEmail log' : 'SettingsMembersEmail log')
  })

  it('AC-31.15 shows a Member neither the item nor the page', async () => {
    scene.tenants = [asRole('Member')]
    serve()
    renderApp('/app/members')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(linkNames()).not.toContain('Members')
    expect(paths().filter((path) => path.startsWith('/api/admin/members'))).toEqual([])
  })
})

describe('the role in the shell', () => {
  it.each(['Owner', 'Admin', 'Member'] as const)('AC-31.16 the user panel names the role %s in the open company', async (role) => {
    scene.tenants = [asRole(role)]
    serve()
    renderApp('/app/sites')

    expect(await within(await screen.findByRole('complementary')).findByText(role)).toBeTruthy()
  })

  it('AC-31.3 the role and permissions are those of the open company only', async () => {
    scene.tenants = [asRole('Member', 't-alpha', 'Alpha Ltd'), asRole('Owner', 't-beta', 'Beta Ltd')]
    serve()
    renderApp('/app/sites')

    expect(await within(await screen.findByRole('complementary')).findByText('Member')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Workspace: Alpha Ltd. Switch workspace' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'New site' })).toBeNull()
  })
})

describe('the past-due banner', () => {
  const banner = 'Payment for CoreSuite is overdue'

  it('AC-31.25 is shown to an owner', async () => {
    scene.tenants = [pastDue]
    serve()
    renderApp('/app/sites')

    expect(await screen.findByText(banner)).toBeTruthy()
  })

  it.each(['Admin', 'Member'] as const)('AC-31.25 is not shown to a %s, who still works as usual', async (role) => {
    scene.tenants = [asRole(role, pastDue.id, pastDue.name, { status: 'PastDue' })]
    serve()
    renderApp('/app/sites')

    await screen.findByRole('heading', { name: 'Sites' })
    expect(screen.queryByText(banner)).toBeNull()
  })
})
