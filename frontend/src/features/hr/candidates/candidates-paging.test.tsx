import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { grace, serve } from '@/test/candidates'
import { holdRequests } from '@/test/paged'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const people = Array.from({ length: 70 }, (_, i) => {
  const n = String(i + 1).padStart(2, '0')
  return { ...grace, id: `c-${n}`, fullName: `Person ${n}`, email: `c${n}@example.com` }
})
const names = () => screen.getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('link')[0]!.textContent)

describe('candidate pages', () => {
  it('AC-52.1 AC-52.2 AC-52.9 pages a named filter and keeps it', async () => {
    const api = serve(people)
    const router = renderApp('/app/candidates?status=Invited&page=2')
    expect(await screen.findByText('Showing 51–70 of 70')).toBeTruthy()
    expect(api.calls[0]!.query).toBe('?status=Invited&page=2')
    expect(screen.getByText('Invited · 70').getAttribute('role')).toBe('status')
    fireEvent.click(screen.getByRole('button', { name: 'Previous' }))
    expect(await screen.findByText('Showing 1–50 of 70')).toBeTruthy()
    expect(router.state.location.search).toEqual({ status: 'Invited' })
  })

  it('AC-52.2 AC-52.8 changing the order returns to page 1, and the tab keeps the order', async () => {
    const api = serve(people)
    const router = renderApp('/app/candidates?page=2')
    await screen.findByText('Showing 51–70 of 70')
    const order = screen.getByRole<HTMLSelectElement>('combobox', { name: 'Order' })
    expect([...order.options].map((o) => o.textContent)).toEqual(['Newest first', 'Oldest first', 'Name'])
    fireEvent.change(order, { target: { value: 'Oldest' } })
    await waitFor(() => expect(router.state.location.search).toEqual({ sort: 'Oldest' }))
    await waitFor(() => expect(names()[0]).toBe('Person 70'))
    expect(api.lists().at(-1)).toBe('?tab=InProgress&sort=Oldest')

    fireEvent.click(screen.getByRole('button', { name: /^Waiting on candidate/ }))
    await waitFor(() => expect(router.state.location.search).toEqual({ tab: 'waiting', sort: 'Oldest' }))
  })

  it('AC-52.7 AC-52.10 keeps the counts over a tab change and hides them for another search', async () => {
    serve(people)
    renderApp('/app/candidates')
    await screen.findByText('Showing 1–50 of 70')
    holdRequests()
    const heading = () => screen.getByRole('heading', { level: 1 }).nextElementSibling?.textContent

    fireEvent.click(screen.getByRole('button', { name: 'Finished 0' }))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Finished 0' }).getAttribute('aria-pressed')).toBe('true'))
    expect(screen.getByRole('button', { name: 'In progress 70' })).toBeTruthy()
    expect(heading()).toBe('0')

    const search = screen.getByRole('searchbox', { name: 'Search candidates' })
    fireEvent.change(search, { target: { value: 'person' } })
    fireEvent.blur(search)
    await waitFor(() => expect(screen.getByRole('button', { name: 'In progress' })).toBeTruthy())
    // No count between the title and the page's action.
    expect(heading()).toBe('New candidate')
  })

  it('AC-52.7 AC-52.10 keeps the count of a named filter over a page change', async () => {
    serve(people)
    renderApp('/app/candidates?status=Invited')
    await screen.findByText('Showing 1–50 of 70')
    holdRequests()
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText('Loading…')
    expect(screen.getByText('Invited · 70')).toBeTruthy()
    expect(screen.getByRole('heading', { level: 1 }).nextElementSibling?.textContent).toBe('70')
  })

  it('AC-52.3 AC-52.7 counts do not depend on the page, and a page past the end offers the first', async () => {
    serve(people)
    renderApp('/app/candidates?page=3')
    expect(await screen.findByText('This page is empty.')).toBeTruthy()
    expect(screen.getByText('The list has 70 candidates.')).toBeTruthy()
    expect(screen.getByRole('button', { name: /^In progress/ }).textContent).toBe('In progress 70')
    fireEvent.click(screen.getByRole('button', { name: 'Back to the first page' }))
    expect(await screen.findByText('Showing 1–50 of 70')).toBeTruthy()
  })
})
