import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { serveEmployees } from '@/test/employees'
import { box, button, names, people, type } from '@/test/employee-list'
import { employeePage, holdRequests } from '@/test/paged'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const blocked = (name: string) => button(name).getAttribute('aria-disabled') === 'true'
const searched = (input: RequestInfo | URL) => new URL((input as Request).url).searchParams.get('search')
const heading = () => screen.getByRole('heading', { level: 1 }).nextElementSibling?.textContent

describe('employee list while loading', () => {
  it('AC-52.7 AC-52.10 keeps the counts while only the page, order or tab changes, the heading following the tab', async () => {
    serveEmployees(people(120))
    renderApp('/app/employees')
    await screen.findByText('Showing 1–50 of 120')
    holdRequests()

    fireEvent.click(button('Next'))
    await screen.findByText('Loading…')
    expect(button('Current 120')).toBeTruthy()
    expect(heading()).toBe('120')

    fireEvent.change(screen.getByRole('combobox', { name: 'Order' }), { target: { value: 'Name' } })
    expect(button('Current 120')).toBeTruthy()
    expect(heading()).toBe('120')

    fireEvent.click(button('Active 0'))
    await waitFor(() => expect(button('Active 0').getAttribute('aria-pressed')).toBe('true'))
    expect(button('Current 120')).toBeTruthy()
    expect(heading()).toBe('0')
  })

  it('AC-52.10 keeps the keyboard focus on Next through a page change and ignores a press while loading', async () => {
    const api = serveEmployees(people(120))
    const router = renderApp('/app/employees')
    await screen.findByText('Showing 1–50 of 120')
    const release = holdRequests()
    const next = button('Next')
    next.focus()

    fireEvent.click(next)
    await screen.findByText('Loading…')
    expect(next.disabled).toBe(false)
    expect(blocked('Next')).toBe(true)
    fireEvent.click(next)
    expect(router.state.location.search).toEqual({ page: 2 })

    await act(async () => {
      release()
      await Promise.resolve()
    })
    expect(await screen.findByText('Showing 51–100 of 120')).toBeTruthy()
    expect(document.activeElement).toBe(next)
    fireEvent.click(next)
    expect(await screen.findByText('Showing 101–120 of 120')).toBeTruthy()
    // The last page: nothing further, and the focus stays.
    expect(blocked('Next')).toBe(true)
    expect(document.activeElement).toBe(next)
    fireEvent.click(next)
    expect(router.state.location.search).toEqual({ page: 3 })
    expect(api.lists()).toHaveLength(3)
  })

  it('AC-52.10 keeps the old rows marked as loading, hides their counts and waits to page until the search is answered', async () => {
    signInAs('Member') // no header button, so the title row holds only the count
    serveEmployees(people(120))
    renderApp('/app/employees')
    await screen.findByText('Showing 1–50 of 120')

    type('person 0')
    // Typed, not committed: Next would apply to the older search.
    expect(blocked('Next')).toBe(true)

    // The new search stays unanswered.
    const answer = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation((input, init) => ((input as Request).url.includes('search=') ? new Promise(() => undefined) : answer(input, init)))
    fireEvent.blur(box())
    await waitFor(() => expect(screen.getByText('Loading…')).toBeTruthy())
    expect(screen.getByText('Person 001').closest('[aria-busy]')!.getAttribute('aria-busy')).toBe('true')
    // The count of the older search is not shown, but keeps its place so that the tabs do not move under the pointer.
    const current = screen.getByRole('button', { name: 'Current' })
    const place = within(current).getByText('120')
    expect(place.getAttribute('aria-hidden')).toBe('true')
    expect(place.className).toContain('invisible')
    expect(screen.getByRole('heading', { level: 1 }).nextElementSibling).toBeNull()
    expect(blocked('Next')).toBe(true)
  })

  it('AC-52.10 a late answer to an older search does not replace a newer one', async () => {
    serveEmployees(people(12))
    renderApp('/app/employees')
    await screen.findByText('Person 001')
    const answer = vi.mocked(fetch).getMockImplementation()!
    let release = () => {}
    const held = new Promise<void>((resolve) => (release = resolve))
    let late: Promise<Response> | undefined
    vi.mocked(fetch).mockImplementation((input, init) => {
      if (searched(input) !== 'person 001') return answer(input, init)
      late = held.then(() => answer(input, init))
      return late
    })

    type('person 001')
    fireEvent.blur(box())
    await waitFor(() => expect(late).toBeDefined())
    type('person 002')
    fireEvent.blur(box())
    await waitFor(() => expect(names()).toEqual(['Person 002']))
    // Deliver the old answer and give the app time to read it.
    await act(async () => {
      release()
      await late
      await new Promise((resolve) => setTimeout(resolve, 50))
    })
    expect(names()).toEqual(['Person 002'])
  })

  it('AC-52.10 a failed page shows the error with Retry', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname === '/api/admin/sites') return { status: 200, body: [] }
      if (url.searchParams.get('page') === '2' && failing) return { status: 500 }
      return { status: 200, body: employeePage(people(60), url) }
    })
    renderApp('/app/employees')
    await screen.findByText('Showing 1–50 of 60')
    fireEvent.click(button('Next'))
    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the employees. Reload the page to try again.')
    failing = false
    fireEvent.click(button('Retry'))
    expect(await screen.findByText('Showing 51–60 of 60')).toBeTruthy()
  })
})
