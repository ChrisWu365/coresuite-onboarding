import { createRouter } from '@tanstack/react-router'
import { act, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { signinCallback } from '@/auth/__mocks__/userManager'
import { getAccessToken } from '@/auth/userManager'
import { routeTree } from '@/routeTree.gen'
import { ada, detailId, detailOf, serveDetail } from '@/test/candidates'
import { alpha } from '@/test/company-access'
import { portalOf, serve as serveHsPortal, token as hsToken } from '@/test/hs-portal'
import { harbour, servePlatform } from '@/test/platform'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { depot } from '@/test/sites'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  document.title = ''
})

const id = '33333333-3333-4333-8333-333333333333'

// Every page of the route tree, with the address to open it at and the title it has before its data arrives.
const pages: Record<string, [address: string, title: string]> = {
  '/$': ['/nothing-here', 'Page not found'],
  '/app/': ['/app', 'Dashboard'],
  '/app/$': ['/app/nothing/here', 'Page not found'],
  '/app/candidates/': ['/app/candidates', 'Candidates'],
  '/app/candidates/$candidateId': [`/app/candidates/${id}`, 'Candidate'],
  '/app/employees/': ['/app/employees', 'Employees'],
  '/app/employees/$employeeId': [`/app/employees/${id}`, 'Employee'],
  '/app/employees/import': ['/app/employees/import', 'Import employees'],
  '/app/sites/': ['/app/sites', 'Sites'],
  '/app/sites/$siteId': [`/app/sites/${id}`, 'Site'],
  '/app/contracts/': ['/app/contracts', 'Contract templates'],
  '/app/contracts/$templateId': [`/app/contracts/${id}`, 'Contract template'],
  '/app/hs-documents/': ['/app/hs-documents', 'H&S documents'],
  '/app/hs-documents/$hsDocumentId': [`/app/hs-documents/${id}`, 'H&S document'],
  '/app/email-templates/': ['/app/email-templates', 'Email templates'],
  '/app/email-templates/$key': ['/app/email-templates/hs-link', 'Email template'],
  '/app/email-outbox': ['/app/email-outbox', 'Email log'],
  '/app/members': ['/app/members', 'Members'],
  '/app/roles': ['/app/roles', 'Roles'],
  '/app/export': ['/app/export', 'Export data'],
  '/platform/': ['/platform', 'Companies'],
  '/platform/$': ['/platform/nothing/here', 'Page not found'],
  '/platform/$tenantId': [`/platform/${id}`, 'Company'],
  '/_portal/onboard/$token': ['/onboard/abc', 'Onboarding'],
  '/_portal/hs/$token': ['/hs/abc', 'H&S documents'],
  '/auth/callback': ['/auth/callback', 'Sign-in'],
}

// Addresses that only send the visitor on.
const redirects = new Set(['/', '/apply/$token'])

describe('AC-47.18 browser tab titles', () => {
  it('knows a title for every page of the route tree, so a new page without one fails here', () => {
    const router = createRouter({ routeTree })
    const routes = Object.values(router.routesById) as unknown as { id: string; children?: unknown }[]
    const leaves = routes.filter((route) => !route.children && !redirects.has(route.id)).map((route) => route.id)
    expect(Object.keys(pages).sort()).toEqual(leaves.sort())
  })

  it.each(Object.entries(pages))('%s is titled', async (route, [address, title]) => {
    if (route.startsWith('/platform')) servePlatform({ platformAdmin: true, tenants: [alpha] })
    else mockUnansweredApi()
    vi.mocked(signinCallback).mockRejectedValue(new Error('used twice'))
    renderApp(address)

    await waitFor(() => expect(document.title).toBe(`${title} · CoreSuite`))
  })

  it('names a loaded person in the tab (detail header)', async () => {
    serveDetail(detailOf())
    renderApp(`/app/candidates/${detailId}`)
    await waitFor(() => expect(document.title).toBe(`${ada.fullName} · CoreSuite`))
  })

  it('names a loaded record in the tab (page header)', async () => {
    mockApi((_method, url) => ({ status: 200, body: url.pathname === `/api/admin/sites/${depot.id}` ? depot : emptyBody(url.pathname) }))
    renderApp(`/app/sites/${depot.id}`)
    await waitFor(() => expect(document.title).toBe(`${depot.name} · CoreSuite`))
  })

  // The page titles itself while loading and its header afterwards: the parent's effect must not overwrite the child's.
  it('names a loaded company in the tab', async () => {
    servePlatform({ platformAdmin: true, tenants: [alpha], companies: [harbour] })
    const router = renderApp(`/platform/${harbour.id}`)
    await screen.findByRole('heading', { level: 1, name: harbour.name })
    await waitFor(() => expect(document.title).toBe(`${harbour.name} · CoreSuite`))

    // A second visit has the company at once: page and header then set their titles in the same commit.
    await act(() => router.navigate({ to: '/platform' }))
    await waitFor(() => expect(document.title).toBe('Companies · CoreSuite'))
    await act(() => router.navigate({ to: '/platform/$tenantId', params: { tenantId: harbour.id } }))
    await screen.findByRole('heading', { level: 1, name: harbour.name })
    expect(document.title).toBe(`${harbour.name} · CoreSuite`)
  })

  it('keeps the name out of the title of a loaded portal page', async () => {
    serveHsPortal({ get: () => ({ status: 200, body: portalOf([]) }) })
    renderApp(`/hs/${hsToken}`)
    await screen.findByRole('heading', { level: 1, name: 'Hello Ada' })
    expect(document.title).toBe('H&S documents · CoreSuite')
  })

  it('titles the refusal of a page the role cannot read', async () => {
    signInAs('Member')
    mockUnansweredApi()
    renderApp('/app/members')
    await waitFor(() => expect(document.title).toBe('No access · CoreSuite'))
  })

  it('titles the console refusal', async () => {
    servePlatform({ platformAdmin: false, tenants: [alpha] })
    renderApp('/platform')
    await waitFor(() => expect(document.title).toBe('No access · CoreSuite'))
  })
})
