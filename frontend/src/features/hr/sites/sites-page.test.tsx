import { fireEvent, screen, waitFor, within } from '@testing-library/react'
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
    expect(row.getByRole('button', { name: 'Deactivate Auckland Depot' }).getAttribute('data-variant')).toBe('ghost')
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
    expect(rowOf('Old Yard').getByRole('button', { name: 'Activate Old Yard' })).toBeTruthy()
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

describe('activate and deactivate', () => {
  it('AC-01.34 / AC-24.14 deactivates a site without active assignments, with no dialog, and reloads the list', async () => {
    const api = serve([depot], () => ({ status: 200, body: { ...depot, isActive: false } }))
    renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Auckland Depot' }))

    await waitFor(() => expect(api.calls.filter((call) => call.method === 'GET' && call.path === '/api/admin/sites')).toHaveLength(2))
    expect(api.writes()).toEqual([
      { method: 'PUT', path: `/api/admin/sites/${depot.id}/active`, query: '', body: { isActive: false, endActiveAssignments: false } },
    ])
  })

  it('reactivates an inactive site', async () => {
    const api = serve([yard], () => ({ status: 200, body: { ...yard, isActive: true } }))
    renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('switch', { name: 'Show inactive' }))

    fireEvent.click(await screen.findByRole('button', { name: 'Activate Old Yard' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]).toMatchObject({ path: `/api/admin/sites/${yard.id}/active`, body: { isActive: true } })
  })

  it('reports a failed status change and leaves the row in place', async () => {
    serve([depot], () => ({ status: 404, body: { status: 404, title: 'Not Found' } }))
    renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Auckland Depot' }))

    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toBe('Could not change the site status. Please try again.')
    expect(screen.getByText('Auckland Depot')).toBeTruthy()
  })

  describe('with active assignments', () => {
    const refusal = {
      status: 409,
      body: { status: 409, title: 'Conflict', errors: { status: ['Site has active assignments.'] }, activeAssignmentCount: 3 },
    }
    const path = `/api/admin/sites/${depot.id}/active`

    it('AC-01.34 / AC-24.14 asks for confirmation stating the number of assignments, and Cancel sends nothing further', async () => {
      const api = serve([depot], () => refusal)
      renderApp('/app/sites')

      fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Auckland Depot' }))
      const dialog = within(await screen.findByRole('dialog', { name: 'Deactivate site' }))
      expect(dialog.getByText(/will end all\s+3 active assignments/)).toBeTruthy()
      expect(screen.queryByRole('alert')).toBeNull()

      fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
      expect(api.writes()).toHaveLength(1)
      expect(screen.getByText('Auckland Depot')).toBeTruthy()
    })

    it('AC-21.8 shows the confirm button as a danger action', async () => {
      serve([depot], () => refusal)
      renderApp('/app/sites')

      fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Auckland Depot' }))
      const dialog = within(await screen.findByRole('dialog', { name: 'Deactivate site' }))

      expect(dialog.getByRole('button', { name: 'Deactivate and end assignments' }).className).toContain('text-danger')
    })

    it('AC-01.34 / AC-24.14 Confirm resends with endActiveAssignments and the site becomes inactive', async () => {
      let first = true
      const api = serve([depot], () => {
        if (first) {
          first = false
          return refusal
        }
        return { status: 200, body: { ...depot, isActive: false } }
      })
      renderApp('/app/sites')
      fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Auckland Depot' }))
      const dialog = within(await screen.findByRole('dialog', { name: 'Deactivate site' }))

      fireEvent.click(dialog.getByRole('button', { name: 'Deactivate and end assignments' }))

      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
      expect(api.writes().map((call) => call.body)).toEqual([
        { isActive: false, endActiveAssignments: false },
        { isActive: false, endActiveAssignments: true },
      ])
      expect(api.writes().every((call) => call.path === path)).toBe(true)
      await waitFor(() => expect(api.calls.filter((call) => call.method === 'GET' && call.path === '/api/admin/sites').length).toBeGreaterThan(1))
    })

    it('reports a failed confirmed deactivation instead of reopening the dialog', async () => {
      serve([depot], (call) =>
        (call.body as { endActiveAssignments: boolean }).endActiveAssignments
          ? { status: 500, body: { status: 500, title: 'Server error' } }
          : refusal,
      )
      renderApp('/app/sites')
      fireEvent.click(await screen.findByRole('button', { name: 'Deactivate Auckland Depot' }))
      const dialog = within(await screen.findByRole('dialog', { name: 'Deactivate site' }))

      fireEvent.click(dialog.getByRole('button', { name: 'Deactivate and end assignments' }))

      expect((await screen.findByRole('alert')).textContent).toBe('Could not change the site status. Please try again.')
      expect(screen.queryByRole('dialog')).toBeNull()
    })
  })
})
