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
  it('AC-13.19 shows every column, in the order the server sent, with times in NZ time', async () => {
    const api = serve([ada, grace])
    renderApp('/candidates')

    const row = within(await screen.findByRole('row', { name: /Ada Lovelace/ }))
    expect(row.getByText('ada@example.com')).toBeTruthy()
    expect(row.getByText('Engineer')).toBeTruthy()
    expect(row.getByText('Pending review').className).toContain('bg-amber-50')
    expect(row.getByText(/^3 Dec 2026, 12:30\spm$/)).toBeTruthy()
    expect(row.getByText(/^1 Dec 2026, 1:00\spm$/)).toBeTruthy()
    // A candidate that has not submitted yet has no submission time.
    expect(rowOf('Grace Hopper').getByText('Invited').className).toContain('bg-amber-50')
    expect(rowOf('Grace Hopper').getByText('—')).toBeTruthy()
    const names = screen.getAllByRole('link', { name: /Lovelace|Hopper/ }).map((link) => link.textContent)
    expect(names).toEqual(['Ada Lovelace', 'Grace Hopper'])
    expect(api.calls[0]).toMatchObject({ path: '/api/admin/candidates', query: '' })
  })

  it('AC-13.19 sends the chosen status to the server and marks the pill pressed', async () => {
    const api = serve([ada, grace])
    renderApp('/candidates')
    await screen.findByText('Ada Lovelace')

    fireEvent.click(screen.getByRole('button', { name: 'Invited' }))

    await screen.findByText('Grace Hopper')
    expect(screen.queryByText('Ada Lovelace')).toBeNull()
    expect(api.calls.at(-1)!.query).toBe('?status=Invited')
    expect(screen.getByRole('button', { name: 'Invited' }).getAttribute('aria-pressed')).toBe('true')

    fireEvent.click(screen.getByRole('button', { name: 'Contract ready' }))
    expect(await screen.findByText('No candidates with this status')).toBeTruthy()
    expect(api.calls.at(-1)!.query).toBe('?status=ContractReady')
    expect(screen.queryByRole('button', { name: 'Add a candidate' })).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: 'All' }))
    await screen.findByText('Ada Lovelace')
    expect(api.calls.at(-1)!.query).toBe('')
  })

  it('AC-16.14 filters by Ready for activation', async () => {
    const api = serve([ada, { ...grace, status: 'ReadyForActivation' }])
    renderApp('/candidates')
    await screen.findByText('Ada Lovelace')

    fireEvent.click(screen.getByRole('button', { name: 'Ready for activation' }))

    await screen.findByText('Grace Hopper')
    expect(screen.queryByText('Ada Lovelace')).toBeNull()
    expect(api.calls.at(-1)!.query).toBe('?status=ReadyForActivation')
  })

  it('filters by name, email or position as the user types, without a new request', async () => {
    const api = serve([ada, grace])
    renderApp('/candidates')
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

  it('opens the candidate on a row click and on the name link', async () => {
    serve([ada, grace], undefined, (id) => detailOf({ ...(id === grace.id ? grace : ada) }))
    const router = renderApp('/candidates')

    fireEvent.click(await screen.findByText('Engineer'))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/candidates/${ada.id}`))
    // The detail page loads the candidate it was opened for, not just any candidate.
    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()

    await router.navigate({ to: '/candidates' })
    fireEvent.click(await screen.findByRole('link', { name: 'Grace Hopper' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe(`/candidates/${grace.id}`))
    expect(await screen.findByRole('heading', { name: 'Grace Hopper' })).toBeTruthy()
  })

  it('shows an empty state whose button opens the create form', async () => {
    serve([])
    renderApp('/candidates')

    expect(await screen.findByText('No candidates yet')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Add a candidate' }))
    expect(await screen.findByRole('dialog', { name: 'New candidate' })).toBeTruthy()
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp('/candidates')

    const alert = await screen.findByRole('alert', {}, { timeout: 10_000 })
    expect(alert.textContent).toBe('Could not load the candidates. Reload the page to try again.')
  }, 15_000)

  it('retries a failed load and then lists the candidates', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== '/api/admin/candidates') return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: [ada] }
    })
    renderApp('/candidates')

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Ada Lovelace')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)

  it('links to the page from the navigation', async () => {
    serve([])
    renderApp('/candidates')

    expect((await screen.findByRole('link', { name: 'Candidates' })).className).toContain('text-indigo-600')
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' }).textContent).toBe('CoreSuite/Candidates')
  })
})
