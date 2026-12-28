import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { serveEmployees } from '@/test/employees'
import { box, button, names, people, type } from '@/test/employee-list'
import { employeePage } from '@/test/paged'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})


describe('employee pages', () => {
  it('AC-52.1 AC-52.2 shows 50 with the range, keeps the page in the URL and over Back from a detail page', async () => {
    const api = serveEmployees(people(120))
    const router = renderApp('/app/employees')

    expect(await screen.findByText('Showing 1–50 of 120')).toBeTruthy()
    expect(names()).toHaveLength(50)
    expect(button('Previous').getAttribute('aria-disabled')).toBe('true')
    fireEvent.click(button('Next'))
    expect(await screen.findByText('Showing 51–100 of 120')).toBeTruthy()
    expect(router.state.location.search).toEqual({ page: 2 })
    expect(api.lists().at(-1)).toBe('?currentOnly=true&page=2')

    fireEvent.click(screen.getByRole('link', { name: 'Person 051' }))
    await waitFor(() => expect(router.state.location.pathname).toContain('051'))
    act(() => router.history.back())
    expect(await screen.findByText('Showing 51–100 of 120')).toBeTruthy()

    fireEvent.click(button('Previous'))
    await waitFor(() => expect(router.state.location.search).toEqual({}))
  })

  it('AC-52.1 has no Previous or Next with one page', async () => {
    serveEmployees(people(50))
    renderApp('/app/employees')
    expect(await screen.findByText('Showing 1–50 of 50')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Next' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Previous' })).toBeNull()
  })

  it.each([
    ['tab', () => fireEvent.click(screen.getByRole('button', { name: /^Onboarding/ })), { status: 'OnboardingInProgress' }],
    ['site', () => fireEvent.change(screen.getByRole('combobox', { name: 'Filter by site' }), { target: { value: 'none' } }), { site: 'none' }],
    ['order', () => fireEvent.change(screen.getByRole('combobox', { name: 'Order' }), { target: { value: 'Name' } }), { sort: 'Name' }],
    ['search', () => type('person'), {}],
  ])('AC-52.2 AC-52.8 changing the %s returns to page 1', async (_what, change, search) => {
    serveEmployees(people(120))
    const router = renderApp('/app/employees?page=2')
    await screen.findByText('Showing 51–100 of 120')
    change()
    await waitFor(() => expect(router.state.location.search).toEqual(search))
    expect(await screen.findByText('Showing 1–50 of 120')).toBeTruthy()
  })

  it('AC-52.3 says a page past the end is empty and goes back to the first', async () => {
    serveEmployees(people(3))
    const router = renderApp('/app/employees?page=9')
    expect(await screen.findByText('This page is empty.')).toBeTruthy()
    expect(screen.getByText('The list has 3 employees.')).toBeTruthy()
    fireEvent.click(button('Back to the first page'))
    await screen.findByText('Showing 1–3 of 3')
    expect(router.state.location.search).toEqual({})
  })

  it('AC-52.3 AC-52.8 an unknown page or order in the URL is the default', async () => {
    const api = serveEmployees(people(3))
    renderApp('/app/employees?page=0&sort=Height')
    await screen.findByText('Showing 1–3 of 3')
    expect(api.lists()).toEqual(['?currentOnly=true'])
  })

  it('AC-52.8 offers the three orders and asks the server for the chosen one', async () => {
    const api = serveEmployees(people(3))
    renderApp('/app/employees?sort=StartDate')
    await screen.findByText('Person 001')
    const order = screen.getByRole<HTMLSelectElement>('combobox', { name: 'Order' })
    expect([...order.options].map((o) => o.textContent)).toEqual(['Newest first', 'Name', 'Start date, latest first'])
    expect(order.value).toBe('StartDate')
    expect(api.lists()).toEqual(['?currentOnly=true&sort=StartDate'])
  })

  it('AC-52.6 AC-52.11 the search field takes at most 254 characters and its text stays out of the URL', async () => {
    serveEmployees(people(120))
    const router = renderApp('/app/employees')
    await screen.findByText('Person 001')
    expect(box().maxLength).toBe(254)
    expect(box().placeholder).toBe('Search name, position or full email')
    type('person 120')
    await waitFor(() => expect(names()).toEqual(['Person 120']))
    expect(router.history.location.href).toBe('/app/employees')
  })
})

describe('employee filters', () => {
  const siteId = '99999999-9999-4999-8999-999999999999'

  it('AC-52.9 never asks for a site that is not active', async () => {
    const api = serveEmployees(people(3))
    renderApp(`/app/employees?site=${siteId}`)
    await screen.findByText('Person 001')
    expect(api.lists()).toEqual(['?currentOnly=true'])
  })

  it('AC-52.9 sends the site id as it is without sites.read', async () => {
    signInAs('Member', ['employees.read'])
    const api = serveEmployees(people(3))
    renderApp(`/app/employees?site=${siteId}`)
    expect(await screen.findByText('No employees at this site')).toBeTruthy()
    expect(api.lists()).toEqual([`?currentOnly=true&siteId=${siteId}`])
  })

  it('AC-52.9 sends the site id as it is when the site list cannot be loaded', async () => {
    mockApi((_method, url) => (url.pathname === '/api/admin/sites' ? { status: 500 } : { status: 200, body: employeePage(people(3), url) }))
    renderApp(`/app/employees?site=${siteId}`)
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.map(([r]) => new URL((r as Request).url).search)).toContain(`?currentOnly=true&siteId=${siteId}`))
  })

  it('AC-52.15 says the company is empty, not the tab, when nothing exists', async () => {
    serveEmployees([])
    renderApp('/app/employees?status=Inactive')
    expect(await screen.findByText('No employees yet')).toBeTruthy()
  })
})
