import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import type { DashboardOverview } from './dashboard-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const nobody = { active: null, activeSites: null, onboarding: null, onboardingFirstStart: null, onboardingLastStart: null, offboarding: null, nextOffboardingName: null, nextOffboardingDate: null, notAssigned: null }
const overviewOf = (over: Partial<DashboardOverview> = {}): DashboardOverview => ({ workforce: nobody, onboarding: [], compliance: [], sites: [], unassigned: [], ...over })

function serve(overview: DashboardOverview) {
  mockApi((_method, url) => {
    if (url.pathname.endsWith('/overview')) return { status: 200, body: overview }
    if (url.pathname.endsWith('/attention-counts')) return { status: 200, body: { candidatesNeedingYou: null, failedEmails: null } }
    return { status: 200, body: [] }
  })
}

describe('AC-31.10 the dashboard shows only what the member can read', () => {
  it('draws no tile for a count the server sent as null, and never a 0', async () => {
    signInAs('Member', ['employees.read', 'sites.read'])
    serve(overviewOf({ workforce: { ...nobody, active: 7, activeSites: 2, offboarding: 0, notAssigned: 1 } }))
    renderApp('/app')

    const workforce = within(await screen.findByRole('region', { name: 'Workforce' }))
    expect(workforce.getAllByRole('link').filter((link) => link.textContent !== 'All employees').map((link) => link.textContent)).toEqual([
      'Active7Across 2 sites',
      'Offboarding0None',
      'Not assigned to a site1Needs a site',
    ])
    expect(workforce.queryByText('Onboarding')).toBeNull()
  })

  it('has no Workforce card when every count is null, no Onboarding list without candidates.read and no site card without sites.read', async () => {
    signInAs('Member', ['emails.read'])
    serve(overviewOf())
    renderApp('/app')

    expect(await screen.findByRole('region', { name: 'Contracts & compliance' })).toBeTruthy()
    for (const name of ['Workforce', 'Onboarding', 'Site allocation']) expect(screen.queryByRole('region', { name })).toBeNull()
  })

  it('shows the tasks and sites the server sent, and no badge on a menu item that is not there', async () => {
    signInAs('Member')
    serve(overviewOf({ workforce: { ...nobody, active: 1, activeSites: 1, onboarding: 0, offboarding: 0, notAssigned: 0 }, sites: [{ siteId: 's-1', siteName: 'Auckland Depot', headcount: 1 }] }))
    renderApp('/app')

    expect(await screen.findByText('Auckland Depot')).toBeTruthy()
    expect(within(screen.getByRole('navigation', { name: 'Main' })).queryByText(/waiting/)).toBeNull()
  })
})
