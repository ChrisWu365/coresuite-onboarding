import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { ada, detailOf, grace, serve } from '@/test/candidates'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

function rowOf(name: string) {
  return within(screen.getByRole('row', { name: new RegExp(name) }))
}

describe('candidate list', () => {
  it('AC-22.13 shows avatar, name with email, job role, status, next step, submitted and created dates, in the order the server sent', async () => {
    const api = serve([ada, grace])
    renderApp('/app/candidates')

    const row = within(await screen.findByRole('row', { name: /Ada Lovelace/ }))
    expect(row.getByText('AL')).toBeTruthy()
    expect(row.getByText('ada@example.com')).toBeTruthy()
    expect(row.getByText('Engineer')).toBeTruthy()
    expect(row.getByText('Pending review').className).toContain('bg-warning-soft')
    // The admin's own work is in the accent colour, waiting on someone else is muted.
    expect(row.getByText('Review details').className).toContain('text-accent')
    // NZ day: 2026-12-02 23:30 UTC is 3 Dec in Auckland.
    expect(row.getByText('3 Dec 2026')).toBeTruthy()
    expect(row.getByText('1 Dec 2026')).toBeTruthy()
    // A candidate that has not submitted yet has no submission date.
    expect(rowOf('Grace Hopper').getByText('Invited').className).toContain('bg-warning-soft')
    expect(rowOf('Grace Hopper').getByText('Waiting for details').className).toContain('text-muted-foreground')
    expect(rowOf('Grace Hopper').getByText('—')).toBeTruthy()
    const names = screen.getAllByRole('link', { name: /Lovelace|Hopper/ }).map((link) => link.textContent)
    expect(names).toEqual(['Ada Lovelace', 'Grace Hopper'])
    expect(api.calls[0]).toMatchObject({ path: '/api/admin/candidates', query: '' })
  })

  it('AC-22.12 loads the list once and shows All plus a tab per status with counts; Pending review and Ready for activation are warning-toned', async () => {
    const api = serve([ada, grace, { ...grace, id: 'g-2', fullName: 'Grace Two', status: 'ReadyForActivation' }])
    renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')

    expect(api.calls.filter((call) => call.path === '/api/admin/candidates')).toHaveLength(1)
    const tabs = within(screen.getByRole('navigation', { name: 'Status filter' }))
    expect(tabs.getAllByRole('button').map((button) => button.textContent)).toEqual([
      'All 3',
      'Invited 1',
      'Details submitted 0',
      'Pending review 1',
      'Contract ready 0',
      'Contract signed 0',
      'Ready for activation 1',
      'Active 0',
      'Rejected 0',
    ])
    const warning = tabs.getByRole('button', { name: /^Pending review/ }).querySelector('span')!
    expect(warning.className).toContain('text-warning')
    expect(tabs.getByRole('button', { name: /^Invited/ }).querySelector('span')!.className).toContain('text-muted-foreground')
    // A warning count that is zero stays muted.
    expect(tabs.getByRole('button', { name: /^Details submitted/ }).querySelector('span')!.className).toContain('text-muted-foreground')
  })

  it('AC-22.12 a status tab filters the loaded list without a new request and keeps its status in the URL', async () => {
    const api = serve([ada, grace])
    const router = renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')
    const requests = api.calls.length

    fireEvent.click(screen.getByRole('button', { name: /^Invited/ }))

    await vi.waitFor(() => expect(screen.queryByText('Ada Lovelace')).toBeNull())
    expect(screen.getByText('Grace Hopper')).toBeTruthy()
    expect(screen.getByRole('button', { name: /^Invited/ }).getAttribute('aria-pressed')).toBe('true')
    expect(router.state.location.search).toEqual({ status: 'Invited' })

    fireEvent.click(screen.getByRole('button', { name: /^Contract ready/ }))
    expect(await screen.findByText('No candidates with this status')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Add a candidate' })).toBeNull()

    // All is the default: it leaves no status in the URL.
    fireEvent.click(screen.getByRole('button', { name: /^All/ }))
    await screen.findByText('Ada Lovelace')
    expect(router.state.location.search).toEqual({})
    expect(api.calls).toHaveLength(requests)
  })

  it('AC-22.12 opens on the tab named in the URL (AC-16.14: Ready for activation)', async () => {
    serve([ada, { ...grace, status: 'ReadyForActivation' }])
    renderApp('/app/candidates?status=ReadyForActivation')

    await screen.findByText('Grace Hopper')
    expect(screen.queryByText('Ada Lovelace')).toBeNull()
    expect(screen.getByRole('button', { name: /^Ready for activation/ }).getAttribute('aria-pressed')).toBe('true')
  })

  it('AC-22.12 an unknown status in the URL falls back to All', async () => {
    serve([ada, grace])
    renderApp('/app/candidates?status=Nonsense')

    await screen.findByText('Ada Lovelace')
    expect(screen.getByRole('button', { name: /^All/ }).getAttribute('aria-pressed')).toBe('true')
  })

  it('AC-22.12 the counts follow the search', async () => {
    serve([ada, grace])
    renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')

    fireEvent.change(screen.getByRole('searchbox', { name: 'Search candidates' }), { target: { value: 'admiral' } })

    await vi.waitFor(() => expect(screen.getByRole('button', { name: /^All/ }).textContent).toBe('All 1'))
    expect(screen.getByRole('button', { name: /^Pending review/ }).textContent).toBe('Pending review 0')
    expect(screen.getByRole('button', { name: /^Invited/ }).textContent).toBe('Invited 1')
  })

  it('filters by name, email or position as the user types, without a new request', async () => {
    const api = serve([ada, grace])
    renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')
    const search = screen.getByRole('searchbox', { name: 'Search candidates' })
    const requests = api.calls.length

    fireEvent.change(search, { target: { value: ' ADMIRAL ' } })
    expect(screen.getByText('Grace Hopper')).toBeTruthy()
    expect(screen.queryByText('Ada Lovelace')).toBeNull()

    fireEvent.change(search, { target: { value: 'ada@' } })
    expect(screen.getByText('Ada Lovelace')).toBeTruthy()
    expect(screen.queryByText('Grace Hopper')).toBeNull()

    fireEvent.change(search, { target: { value: 'nothing like this' } })
    expect(screen.getByText('No candidates match your search.')).toBeTruthy()
    expect(api.calls).toHaveLength(requests)
  })

  it('AC-22.13 opens the candidate through the name link only', async () => {
    serve([ada, grace], undefined, (id) => detailOf({ ...(id === grace.id ? grace : ada) }))
    const router = renderApp('/app/candidates')

    // A click elsewhere in the row does nothing: the name link is the one way in.
    fireEvent.click(await screen.findByText('Engineer'))
    expect(router.state.location.pathname).toBe('/app/candidates')

    fireEvent.click(screen.getByRole('link', { name: 'Ada Lovelace' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/app/candidates/${ada.id}`))
    // The detail page loads the candidate it was opened for, not just any candidate.
    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()

    await router.navigate({ to: '/app/candidates' })
    fireEvent.click(await screen.findByRole('link', { name: 'Grace Hopper' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/app/candidates/${grace.id}`))
    expect(await screen.findByRole('heading', { name: 'Grace Hopper' })).toBeTruthy()
  })

  it('shows an empty state whose button opens the create form', async () => {
    serve([])
    renderApp('/app/candidates')

    expect(await screen.findByText('No candidates yet')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Add a candidate' }))
    expect(await screen.findByRole('dialog', { name: 'New candidate' })).toBeTruthy()
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp('/app/candidates')

    const alert = await screen.findByRole('alert', {}, { timeout: 10_000 })
    expect(alert.textContent).toBe('Could not load the candidates. Reload the page to try again.')
  }, 15_000)

  it('retries a failed load and then lists the candidates', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== '/api/admin/candidates') return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: [ada] }
    })
    renderApp('/app/candidates')

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Ada Lovelace')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)

  it('links to the page from the navigation', async () => {
    serve([])
    renderApp('/app/candidates')

    expect((await screen.findByRole('link', { name: 'Candidates' })).getAttribute('aria-current')).toBe('page')
    expect(screen.getByRole('heading', { level: 1, name: 'Candidates' })).toBeTruthy()
  })
})
