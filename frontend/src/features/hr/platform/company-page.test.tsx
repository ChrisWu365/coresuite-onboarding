import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { coastal, harbour, refusal, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const summaryCard = () => within(screen.getByRole('heading', { name: 'Summary' }).closest('section')!)

describe('company page', () => {
  it('AC-34.9 shows the company with its status, last day, created day (NZ) and active members', async () => {
    servePlatform()
    renderApp('/platform/t-kauri')

    expect(await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })).toBeTruthy()
    const summary = summaryCard()
    expect(summary.getByText('Trial').getAttribute('data-tone')).toBe('info')
    expect(summary.getByText('15 Mar 2027')).toBeTruthy()
    expect(summary.getByText('18 Dec 2026')).toBeTruthy()
    expect(summary.getByText('0')).toBeTruthy()
    expect(within(screen.getByRole('main')).getByRole('link', { name: 'Companies' }).getAttribute('href')).toBe('/platform')
    expect(screen.queryByText('Company created')).toBeNull()
  })

  it('AC-34.9 says "No end date" for a company without a last day, and no "Expired"', async () => {
    servePlatform({ companies: [harbour] })
    renderApp('/platform/t-harbour')

    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    expect(summaryCard().getByText('No end date')).toBeTruthy()
    expect(screen.queryByText('Expired')).toBeNull()
  })

  it('AC-34.9 shows "Expired" next to the status once the last day has passed', async () => {
    servePlatform({ companies: [coastal] })
    renderApp('/platform/t-coastal')

    await screen.findByRole('heading', { name: 'Coastal Hire', level: 1 })
    expect(summaryCard().getByText('Expired').getAttribute('data-tone')).toBe('danger')
  })

  it('shows a load error with Retry', async () => {
    servePlatform({ one: { status: 500, body: { title: 'Server error', status: 500 } } })
    renderApp('/platform/t-kauri')
    expect(await screen.findByRole('button', { name: 'Retry' })).toBeTruthy()
  })

  it('shows "not found" without a Retry for an unknown company', async () => {
    servePlatform()
    renderApp('/platform/t-missing')

    expect(await screen.findByText('Not Found')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('AC-34.3 shows the access-refused page when the API answers 403 platform_forbidden', async () => {
    servePlatform({ one: refusal(403, 'platform_forbidden') })
    renderApp('/platform/t-kauri')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
  })
})
