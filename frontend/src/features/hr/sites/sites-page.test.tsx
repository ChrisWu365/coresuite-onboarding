import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { depot, rowOf, serve, yard } from '@/test/sites'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('site list', () => {
  it('shows active sites with status badge, address and the update time in NZ time', async () => {
    const api = serve([depot, yard])
    renderApp('/app/sites')

    const row = within(await screen.findByRole('row', { name: /Auckland Depot/ }))
    expect(row.getByText('1 Queen Street, Auckland')).toBeTruthy()
    expect(row.getByText('Active').className).toContain('bg-success-soft')
    expect(row.getByText(/^3 Dec 2026, 12:30\spm$/)).toBeTruthy()
    expect(screen.queryByText('Old Yard')).toBeNull()
    expect(api.calls[0]).toMatchObject({ path: '/api/admin/sites', query: '?includeInactive=false' })
  })

  it('AC-24.13 shows the number of sites shown in the header, the column headers and ghost row actions named for the site', async () => {
    serve([depot, { ...yard, isActive: true }])
    renderApp('/app/sites')

    const row = within(await screen.findByRole('row', { name: /Auckland Depot/ }))
    expect(screen.getByRole('heading', { name: 'Sites' }).parentElement?.textContent).toContain('2')
    expect(screen.getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual(['Name', 'Address', 'Status', 'Last updated', 'Actions'])
    expect(row.getByRole('button', { name: 'Edit Auckland Depot' }).getAttribute('data-variant')).toBe('ghost')
    expect(row.getByRole('button', { name: 'Edit Auckland Depot' }).getAttribute('data-variant')).toBe('ghost')
    expect(row.queryByRole('button', { name: /activate/i })).toBeNull() // AC-47.19: on the site's page only
    expect(screen.getByRole('button', { name: 'New site' }).getAttribute('data-variant')).toBe('primary')

    fireEvent.change(screen.getByRole('searchbox', { name: 'Search sites' }), { target: { value: 'queen' } })
    expect(screen.getByRole('heading', { name: 'Sites' }).parentElement?.textContent).toContain('1')
  })

  it('includes inactive sites when "Show inactive" is switched on', async () => {
    const api = serve([depot, yard])
    renderApp('/app/sites')
    await screen.findByText('Auckland Depot')

    fireEvent.click(screen.getByRole('switch', { name: 'Show inactive' }))

    await screen.findByText('Old Yard')
    expect(rowOf('Old Yard').getByText('Inactive').className).toContain('bg-neutral-soft')
    expect(rowOf('Old Yard').getByRole('button', { name: 'Edit Old Yard' })).toBeTruthy()
    expect(api.calls.at(-1)!.query).toBe('?includeInactive=true')
  })

  it('filters by name or address as the user types', async () => {
    serve([depot, { ...yard, isActive: true }])
    renderApp('/app/sites')
    await screen.findByText('Auckland Depot')
    const search = screen.getByRole('searchbox', { name: 'Search sites' })

    fireEvent.change(search, { target: { value: ' queen ' } })
    expect(screen.getByText('Auckland Depot')).toBeTruthy()
    expect(screen.queryByText('Old Yard')).toBeNull()

    fireEvent.change(search, { target: { value: 'nothing like this' } })
    expect(screen.getByText('No sites match your search.')).toBeTruthy()
  })

  it('shows an empty state whose button opens the create form', async () => {
    serve([])
    renderApp('/app/sites')

    expect(await screen.findByText('No active sites')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Add a site' }))
    expect(await screen.findByRole('dialog', { name: 'New site' })).toBeTruthy()
  })

  it('words the empty state differently when inactive sites are included too', async () => {
    serve([])
    renderApp('/app/sites')
    await screen.findByText('No active sites')

    fireEvent.click(screen.getByRole('switch', { name: 'Show inactive' }))

    expect(await screen.findByText('No sites yet')).toBeTruthy()
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp('/app/sites')

    // The query retries with backoff before giving up.
    const alert = await screen.findByRole('alert', {}, { timeout: 10_000 })
    expect(alert.textContent).toBe('Could not load the sites. Reload the page to try again.')
  }, 15_000)

  it('retries a failed load and then lists the sites', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== '/api/admin/sites') return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: [depot] }
    })
    renderApp('/app/sites')

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Auckland Depot')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)
})
