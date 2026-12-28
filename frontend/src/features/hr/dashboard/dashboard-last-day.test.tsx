import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import type { DashboardOverview, DashboardTask } from './dashboard-api'

vi.mock('@/auth/userManager')

const employeeId = '55555555-5555-4555-8555-555555555555'

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function openWith(over: Pick<DashboardTask, 'count' | 'names' | 'subjectId'>) {
  const overview: DashboardOverview = {
    workforce: { active: 0, activeSites: 0, onboarding: 0, onboardingFirstStart: null, onboardingLastStart: null, offboarding: 0, nextOffboardingName: null, nextOffboardingDate: null, notAssigned: 0 },
    onboarding: [],
    compliance: [{ kind: 'LastDayPassed', overdue: true, since: '2026-12-23T00:00:00Z', detail: null, ...over }],
    sites: [],
    unassigned: [],
  }
  mockApi((_method, url) => {
    if (url.pathname.endsWith('/overview')) return { status: 200, body: overview }
    if (url.pathname.endsWith('/activity')) return { status: 200, body: [] }
    return { status: 200, body: { candidatesNeedingYou: 0, failedEmails: 0 } }
  })
  renderApp('/app')
  return within(await screen.findByRole('region', { name: 'Contracts & compliance' })).findByRole('link')
}

describe('AC-46.30 last day has passed', () => {
  it('opens one person', async () => {
    const link = await openWith({ count: 1, names: ['Aroha Ngata'], subjectId: employeeId })

    expect(link.getAttribute('href')).toBe(`/app/employees/${employeeId}`)
    expect(link.textContent).toBe('1Last day has passedAroha Ngata · since 23 Dec 2026Overdue')
  })

  it('AC-47.5 opens the people whose last day has passed for several', async () => {
    const link = await openWith({ count: 2, names: ['Aroha Ngata', 'Sam Patel'], subjectId: null })

    expect(link.getAttribute('href')).toBe('/app/employees?task=last-day-passed')
    expect(link.textContent).toBe('2Last day has passedAroha Ngata, Sam Patel · since 23 Dec 2026Overdue')
  })
})
