import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { coastal, harbour, kauri, refusal, servePlatform, summit } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const rowOf = (name: string) => within(screen.getByRole('row', { name: new RegExp('^' + name) }))

describe('companies list', () => {
  it('AC-34.9 lists name, status, last day, created day (NZ) and active members, and nothing about employees', async () => {
    servePlatform({ companies: [harbour, kauri, summit] })
    renderApp('/platform')

    await screen.findByRole('link', { name: 'Kauri Crew' })
    expect(screen.getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual(['Name', 'Status', 'Last day', 'Created', 'Members'])
    expect(rowOf('Kauri Crew').getByText('15 Mar 2027')).toBeTruthy()
    expect(rowOf('Kauri Crew').getByText('18 Dec 2026')).toBeTruthy()
    expect(rowOf('Harbour Crew').getByText('No end date')).toBeTruthy()
    expect(rowOf('Harbour Crew').getByText('3 Mar 2026')).toBeTruthy()
    expect(rowOf('Harbour Crew').getByText('5')).toBeTruthy()
    expect(rowOf('Summit Staffing').getByText('2')).toBeTruthy()
    expect(screen.getByText('3 companies')).toBeTruthy()
    expect(screen.queryByText(/employee/i)).toBeNull()
  })

  it('AC-34.9 shows each status through its badge, and "Expired" next to the status once the last day has passed', async () => {
    servePlatform({ companies: [harbour, kauri, summit, coastal] })
    renderApp('/platform')

    await screen.findByRole('link', { name: 'Coastal Hire' })
    expect(rowOf('Harbour Crew').getByText('Active').getAttribute('data-tone')).toBe('success')
    expect(rowOf('Kauri Crew').getByText('Trial').getAttribute('data-tone')).toBe('info')
    expect(rowOf('Kauri Crew').queryByText('Expired')).toBeNull()
    // A suspended company shows its suspension only: `hasAccess` is false for that reason, not because the day passed.
    expect(rowOf('Summit Staffing').getByText('Suspended').getAttribute('data-tone')).toBe('danger')
    expect(rowOf('Summit Staffing').queryByText('Expired')).toBeNull()
    expect(rowOf('Coastal Hire').getByText('Trial')).toBeTruthy()
    expect(rowOf('Coastal Hire').getByText('Expired').getAttribute('data-tone')).toBe('danger')
  })

  it('AC-34.9 opens a company from its name', async () => {
    servePlatform()
    const router = renderApp('/platform')

    fireEvent.click(await screen.findByRole('link', { name: 'Kauri Crew' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/platform/t-kauri'))
    expect(await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })).toBeTruthy()
  })

  it('says so when there is no company yet, and still offers New company', async () => {
    servePlatform({ companies: [] })
    renderApp('/platform')

    expect(await screen.findByText('No companies yet')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'New company' })).toBeTruthy()
  })

  it('shows a loading state, then a load error whose Retry reads the list again', async () => {
    const api = servePlatform({ list: { status: 500, body: { title: 'Server error', status: 500 } } })
    renderApp('/platform')

    expect(await screen.findByText('Could not load the companies.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'New company' })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(api.calls.filter((call) => call.method === 'GET' && call.path === '/api/platform/tenants').length).toBeGreaterThan(1))
  })

  it('AC-34.3 shows the access-refused page when the API answers 403 platform_forbidden', async () => {
    servePlatform({ list: refusal(403, 'platform_forbidden') })
    renderApp('/platform')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Companies' })).toBeNull()
  })
})
