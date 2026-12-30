import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { omar, noor } from '@/test/employees'
import { employeePage } from '@/test/paged'
import { mockApi, renderApp } from '@/test/render-app'
import { signInLimited } from '@/test/roles'
import { depot } from '@/test/sites'
import type { Employee } from '@/api/employees-list-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const notice = 'You see the people at your sites'
const overview = {
  workforce: { active: 3, activeSites: 1, onboarding: null, onboardingFirstStart: null, onboardingLastStart: null, offboarding: 1, nextOffboardingName: null, nextOffboardingDate: null, notAssigned: null },
  onboarding: [],
  compliance: [],
  sites: [{ siteId: depot.id, siteName: depot.name, headcount: 3 }],
  unassigned: [],
}

function serve(people: Employee[] = [noor, omar]) {
  const calls: string[] = []
  mockApi((_method, url) => {
    calls.push(url.pathname + url.search)
    if (url.pathname === '/api/admin/sites') return { status: 200, body: [depot] }
    if (url.pathname === '/api/admin/employees') return { status: 200, body: employeePage(people, url) }
    if (url.pathname === '/api/admin/dashboard/overview') return { status: 200, body: overview }
    return { status: 200, body: { candidatesNeedingYou: null, failedEmails: null } }
  })
  return calls
}
const asked = (calls: string[], part: string) => calls.filter((call) => call.includes(part))

describe('AC-55.24 AC-55.25 dashboard of a limited member', () => {
  it('AC-55.24 names the sites, and asks for no set-up steps and no activity', async () => {
    signInLimited()
    const calls = serve()
    renderApp('/app')

    expect(await screen.findByText(notice)).toBeTruthy()
    expect(await within(screen.getByRole('status', { name: notice })).findByText(depot.name)).toBeTruthy()
    expect(await screen.findByRole('region', { name: 'Workforce' })).toBeTruthy()
    expect(screen.getByRole('region', { name: 'Your sites' })).toBeTruthy()
    expect(screen.queryByRole('region', { name: 'Recent activity' })).toBeNull()
    expect(screen.queryByText('Onboarding')).toBeNull()
    expect(screen.queryByText('Not assigned to a site')).toBeNull()
    expect(asked(calls, '/dashboard/setup')).toEqual([])
    expect(asked(calls, '/dashboard/activity')).toEqual([])
  })

  it('AC-55.24 without a site says who can change that, and shows no numbers', async () => {
    signInLimited(0)
    serve([])
    renderApp('/app')

    expect(await screen.findByText('No sites yet')).toBeTruthy()
    expect(screen.getByText(/an owner or admin gives you a site/)).toBeTruthy()
    expect(screen.queryByRole('region', { name: 'Workforce' })).toBeNull()
    expect(screen.queryByText(notice)).toBeNull()
  })

  it('AC-55.24 with a site but nobody at it shows the empty state instead of zeros', async () => {
    signInLimited()
    serve([])
    renderApp('/app')

    expect(await screen.findByText('Nobody at your sites')).toBeTruthy()
    expect(screen.queryByRole('region', { name: 'Workforce' })).toBeNull()
  })
})

describe('AC-55.24 AC-55.25 employee list of a limited member', () => {
  it('AC-55.24 AC-55.25 names the sites and offers no "Not assigned" filter and no company-wide action', async () => {
    signInLimited()
    serve()
    renderApp('/app/employees')

    expect(await screen.findByRole('link', { name: noor.fullName })).toBeTruthy()
    expect(await within(screen.getByRole('status', { name: notice })).findByText(depot.name)).toBeTruthy()
    const filter = screen.getByRole('combobox', { name: 'Filter by site' })
    expect(within(filter).queryByRole('option', { name: 'Not assigned' })).toBeNull()
    expect(screen.queryByRole('link', { name: 'Import employees' })).toBeNull()
    fireEvent.click(screen.getByRole('checkbox', { name: /Select .*Noor/ }))
    const bar = within(screen.getByRole('region', { name: 'Selection' }))
    expect(bar.getByRole('button', { name: 'Email H&S links' })).toBeTruthy()
    expect(bar.queryByRole('button', { name: 'Assign to a site' })).toBeNull()
  })

  it.each([
    ['?site=none', 'withoutSite'],
    ['?task=right-to-work-missing', 'task='],
    ['?task=last-day-passed', 'task='],
  ])('AC-55.17 AC-55.25 an address with %s sends nothing the server refuses', async (search, parameter) => {
    signInLimited()
    const calls = serve()
    renderApp(`/app/employees${search}`)

    expect(await screen.findByRole('link', { name: noor.fullName })).toBeTruthy()
    await waitFor(() => expect(asked(calls, '/api/admin/employees?').length).toBeGreaterThan(0))
    expect(asked(calls, parameter)).toEqual([])
  })

  it('AC-55.17 keeps the two H&S tasks', async () => {
    signInLimited()
    const calls = serve()
    renderApp('/app/employees?task=hs-missing')

    expect(await screen.findByRole('link', { name: noor.fullName })).toBeTruthy()
    expect(asked(calls, 'task=HsMissing').length).toBeGreaterThan(0)
  })

  it('AC-55.24 without a site shows the empty state', async () => {
    signInLimited(0)
    serve([])
    renderApp('/app/employees')

    expect(await screen.findByText('No sites yet')).toBeTruthy()
    expect(screen.queryByRole('searchbox')).toBeNull()
  })

  it('AC-55.24 with nobody at the sites says so', async () => {
    signInLimited()
    serve([])
    renderApp('/app/employees')

    expect(await screen.findByText('Nobody at your sites')).toBeTruthy()
    expect(screen.queryByText('No employees yet')).toBeNull()
  })
})
