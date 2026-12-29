import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { viewEntry } from '@/test/sensitive'
import { activitySentence } from './dashboard/activity-sentences'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('right to work in histories', () => {
  it('AC-56.7 names the changed fields on the employee page', async () => {
    serveEmployeeDetail(
      employeeDetailOf({
        history: [{ action: 'RightToWorkUpdated', fromStatus: null, toStatus: null, reason: 'Status, Visa expiry date', actor: 'admin', occurredAt: '2026-12-01T00:00:00Z' }],
      }),
    )
    renderApp(`/app/employees/${detailId}`)

    const history = within(await screen.findByRole('list', { name: 'History' }))
    expect(history.getByText('Right to work updated')).toBeTruthy()
    expect(history.getByText('Changed: Status, Visa expiry date')).toBeTruthy()
  })

  it('AC-56.7 reads as a sentence in the recent activity', () => {
    expect(activitySentence({ subjectName: 'Noor Khan', actor: 'admin', action: 'RightToWorkUpdated' })).toEqual({ name: 'Noor Khan', rest: ' had the right to work updated' })
  })

  it('AC-56.5 AC-56.22 names the purpose "Edit right to work" in the view log', async () => {
    const entry = viewEntry({ item: 'Right to work details', purpose: 'EditRightToWork' })
    mockApi((_method, url) => {
      if (url.pathname.endsWith('/sensitive-views')) return { status: 200, body: { items: [entry], hasMore: false } }
      return { status: 200, body: url.pathname === `/api/admin/employees/${detailId}` ? employeeDetailOf() : [] }
    })
    renderApp(`/app/employees/${detailId}`)

    expect(await screen.findByText('· Edit right to work')).toBeTruthy()
  })
})

describe('dashboard tasks', () => {
  it('AC-56.11 AC-56.12 AC-56.16 names the visa and right-to-work tasks, without a date for a visa', async () => {
    const task = (kind: string, overdue: boolean, since: string | null) => ({ kind, overdue, count: 1, names: ['Sam'], subjectId: detailId, since, detail: null })
    mockApi((_method, url) => {
      if (!url.pathname.endsWith('/overview')) return { status: 200, body: [] }
      const workforce = { active: 1, activeSites: 0, onboarding: 0, onboardingFirstStart: null, onboardingLastStart: null, offboarding: 0, nextOffboardingName: null, nextOffboardingDate: null, notAssigned: 0 }
      const compliance = [task('VisaExpired', true, null), task('VisaExpiresSoon', false, null), task('RightToWorkMissing', false, '2026-12-02T00:00:00Z')]
      return { status: 200, body: { workforce, onboarding: [], compliance, sites: [], unassigned: [] } }
    })
    renderApp('/app')

    const items = (await within(await screen.findByRole('region', { name: 'Contracts & compliance' })).findAllByRole('listitem')).map((item) => item.textContent)
    expect(items).toEqual(['1Visa expiredSamOverdue', '1Visa expires within 90 daysSam', '1Right to work not recordedSam · since 2 Dec 2026'])
  })
})
