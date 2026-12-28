import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { ada, detailOf, grace, serve } from '@/test/candidates'
import { candidatePage } from '@/test/paged'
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
    expect(api.calls[0]).toMatchObject({ path: '/api/admin/candidates', query: '?tab=InProgress' })
  })

  it('AC-47.11 loads one page and shows four tabs with counts, Needs you warning-toned', async () => {
    const api = serve([ada, grace, { ...grace, id: 'g-2', fullName: 'Grace Two', status: 'Active', stage: 'Finished' }])
    renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')

    expect(api.calls.filter((call) => call.path === '/api/admin/candidates')).toHaveLength(1)
    const tabs = within(screen.getByRole('navigation', { name: 'Status filter' }))
    expect(tabs.getAllByRole('button').map((button) => button.textContent)).toEqual(['In progress 2', 'Needs you 1', 'Waiting on candidate 1', 'Finished 1'])
    expect(tabs.getByRole('button', { name: /^Needs you/ }).querySelector('span')!.className).toContain('text-warning')
    expect(tabs.getByRole('button', { name: /^In progress/ }).querySelector('span')!.className).toContain('text-muted-foreground')
  })

  it('AC-47.11 AC-47.16 a tab asks the server and keeps itself in the URL', async () => {
    const api = serve([ada, grace])
    const router = renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')

    fireEvent.click(screen.getByRole('button', { name: /^Waiting on candidate/ }))

    await vi.waitFor(() => expect(screen.queryByText('Ada Lovelace')).toBeNull())
    expect(screen.getByText('Grace Hopper')).toBeTruthy()
    expect(router.state.location.search).toEqual({ tab: 'waiting' })
    expect(api.lists().at(-1)).toBe('?tab=WaitingOnCandidate')

    fireEvent.click(screen.getByRole('button', { name: /^Finished/ }))
    expect(await screen.findByText('Nobody here.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Add a candidate' })).toBeNull()

    // In progress is the default: it leaves nothing in the URL.
    fireEvent.click(screen.getByRole('button', { name: /^In progress/ }))
    await screen.findByText('Ada Lovelace')
    expect(router.state.location.search).toEqual({})
  })

  it('AC-47.15 the counts follow the search', async () => {
    serve([ada, grace])
    renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')

    fireEvent.change(screen.getByRole('searchbox', { name: 'Search candidates' }), { target: { value: 'admiral' } })

    await vi.waitFor(() => expect(screen.getByRole('button', { name: /^In progress/ }).textContent).toBe('In progress 1'))
    expect(screen.getByRole('button', { name: /^Needs you/ }).textContent).toBe('Needs you 0')
    expect(screen.getByRole('button', { name: /^Waiting on candidate/ }).textContent).toBe('Waiting on candidate 1')
  })

  it('AC-47.17 opens the candidate from the row and from the name link', async () => {
    serve([ada, grace], undefined, (id) => detailOf({ ...(id === grace.id ? grace : ada) }))
    const router = renderApp('/app/candidates')

    fireEvent.click(await screen.findByText('Engineer'))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/app/candidates/${ada.id}`))
    // The detail page loads the candidate it was opened for, not just any candidate.
    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()

    await router.navigate({ to: '/app/candidates' })
    fireEvent.click(await screen.findByRole('link', { name: 'Grace Hopper' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/app/candidates/${grace.id}`))
    expect(await screen.findByRole('heading', { name: 'Grace Hopper' })).toBeTruthy()
  })

  it('AC-52.4 AC-52.5 searches on the server by name, position or whole email address', async () => {
    const api = serve([ada, grace])
    renderApp('/app/candidates')
    await screen.findByText('Ada Lovelace')
    const search = screen.getByRole('searchbox', { name: 'Search candidates' })

    fireEvent.change(search, { target: { value: ' ADMIRAL ' } })
    await vi.waitFor(() => expect(screen.queryByText('Ada Lovelace')).toBeNull())
    expect(screen.getByText('Grace Hopper')).toBeTruthy()
    expect(api.lists().at(-1)).toBe('?tab=InProgress&search=ADMIRAL')

    fireEvent.change(search, { target: { value: 'ada@example.com' } })
    await vi.waitFor(() => expect(screen.queryByText('Grace Hopper')).toBeNull())
    expect(screen.getByText('Ada Lovelace')).toBeTruthy()

    fireEvent.change(search, { target: { value: 'nothing like this' } })
    expect(await screen.findByText('No candidates match your search.')).toBeTruthy()
  })

  it('AC-52.15 shows an empty state whose button opens the create form', async () => {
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
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: candidatePage([ada], url) }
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
