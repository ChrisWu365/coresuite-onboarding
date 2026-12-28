import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Employee } from '@/api/employees-list-api'
import { getAccessToken } from '@/auth/userManager'
import { noor, omar, serveEmployees } from '@/test/employees'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const depot = { id: '11111111-1111-4111-8111-111111111111', name: 'Auckland Depot', address: '', isActive: true, createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }
const quay = { ...depot, id: '22222222-2222-4222-8222-222222222222', name: 'Quay Kitchen' }
const atDepot = { siteId: depot.id, siteName: depot.name }
const atQuay = { siteId: quay.id, siteName: quay.name }

const gone: Employee = { ...noor, id: 'g-1', fullName: 'Gone Away', email: 'gone@example.com', positionTitle: 'Chef', lifecycleStatus: 'Inactive', startDate: null, activeSites: [] }
const ana: Employee = { ...noor, id: 'a-1', fullName: 'Ana Active', email: 'ana@example.com', positionTitle: 'Driver', lifecycleStatus: 'Active', activeSites: [atDepot, atQuay] }
const everyone = [noor, omar, ana, gone]

/** A tab button by its label; its name also carries the count. */
const tab = (label: string) => screen.getByRole('button', { name: new RegExp(`^${label}( \\d+)?$`) })
const listed = () => screen.getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('link')[0]!.textContent)

describe('employee list sites', () => {
  const atBoth = { ...noor, activeSites: [atDepot, atQuay] }
  const atQuayOnly = { ...omar, activeSites: [atQuay] }

  it('AC-22.3 offers All sites, each active site and Not assigned', async () => {
    serveEmployees([atBoth], undefined, [depot, quay])
    renderApp('/app/employees')
    const filter = await screen.findByRole('combobox', { name: 'Filter by site' })
    await within(filter).findByRole('option', { name: 'Quay Kitchen' })

    expect(within(filter).getAllByRole('option').map((option) => option.textContent)).toEqual(['All sites', 'Auckland Depot', 'Quay Kitchen', 'Not assigned'])
  })

  it('AC-22.2 asks the server for the chosen site, and "All sites" clears it', async () => {
    const api = serveEmployees([atBoth, atQuayOnly], undefined, [depot, quay])
    renderApp('/app/employees')
    await screen.findByText('Noor Khan')
    const filter = screen.getByRole('combobox', { name: 'Filter by site' })
    await within(filter).findByRole('option', { name: 'Quay Kitchen' })

    fireEvent.change(filter, { target: { value: depot.id } })
    await vi.waitFor(() => expect(screen.queryByText('Omar Said')).toBeNull())
    expect(screen.getByText('Noor Khan')).toBeTruthy()
    expect(api.lists().at(-1)).toBe(`?currentOnly=true&siteId=${depot.id}`)

    fireEvent.change(filter, { target: { value: quay.id } })
    expect(await screen.findByText('Omar Said')).toBeTruthy()

    fireEvent.change(filter, { target: { value: '' } })
    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan', 'Omar Said']))
    await vi.waitFor(() => expect(api.lists().at(-1)).toBe('?currentOnly=true'))
  })

  it('AC-22.2 "Not assigned" keeps employees without an active site; the tab counts follow the site filter and the search', async () => {
    serveEmployees(everyone, undefined, [depot, quay])
    renderApp('/app/employees')
    await screen.findByText('Noor Khan')
    const filter = screen.getByRole('combobox', { name: 'Filter by site' })

    fireEvent.change(filter, { target: { value: 'none' } })

    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan', 'Omar Said']))
    expect(['Current', 'Active', 'Onboarding', 'Inactive'].map((label) => tab(label).textContent)).toEqual(['Current 2', 'Active 0', 'Onboarding 2', 'Inactive 1'])

    fireEvent.change(screen.getByRole('searchbox', { name: 'Search employees' }), { target: { value: 'omar' } })
    await vi.waitFor(() => expect(listed()).toEqual(['Omar Said']))
    expect(['Current', 'Onboarding', 'Inactive'].map((label) => tab(label).textContent)).toEqual(['Current 1', 'Onboarding 1', 'Inactive 0'])
  })

  it('AC-22.4 explains an empty result for a site', async () => {
    serveEmployees([noor], undefined, [depot])
    renderApp('/app/employees')
    await screen.findByText('Noor Khan')
    await within(screen.getByRole('combobox', { name: 'Filter by site' })).findByRole('option', { name: 'Auckland Depot' })

    fireEvent.change(screen.getByRole('combobox', { name: 'Filter by site' }), { target: { value: depot.id } })

    expect(await screen.findByText('No employees at this site')).toBeTruthy()
  })

  it('AC-23.2 opens with ?site=none and keeps only employees without a site', async () => {
    serveEmployees(everyone, undefined, [depot, quay])
    renderApp('/app/employees?site=none')

    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan', 'Omar Said']))
    expect(screen.getByRole<HTMLSelectElement>('combobox', { name: 'Filter by site' }).value).toBe('none')
  })

  it('AC-23.2 opens with a site id in the URL', async () => {
    serveEmployees([atBoth, atQuayOnly], undefined, [depot, quay])
    renderApp(`/app/employees?site=${depot.id}`)

    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan']))
  })

  it('AC-23.2 falls back to all sites for an unknown value or a site that is not listed', async () => {
    serveEmployees([atBoth, atQuayOnly], undefined, [depot, quay])
    renderApp('/app/employees?site=nonsense')
    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan', 'Omar Said']))
  })

  it('AC-23.2 falls back to all sites for a well-formed id of no active site', async () => {
    serveEmployees([atBoth, atQuayOnly], undefined, [depot, quay])
    renderApp('/app/employees?site=99999999-9999-4999-8999-999999999999')
    await vi.waitFor(() => expect(listed()).toEqual(['Noor Khan', 'Omar Said']))
  })

  it('AC-23.2 writes the chosen site to the URL and keeps the status tab', async () => {
    serveEmployees([atBoth, atQuayOnly], undefined, [depot, quay])
    const router = renderApp('/app/employees?status=OnboardingInProgress')
    await screen.findByText('Noor Khan')
    const filter = screen.getByRole('combobox', { name: 'Filter by site' })
    await within(filter).findByRole('option', { name: 'Quay Kitchen' })

    fireEvent.change(filter, { target: { value: quay.id } })
    await vi.waitFor(() => expect(router.state.location.search).toEqual({ status: 'OnboardingInProgress', site: quay.id }))

    fireEvent.change(filter, { target: { value: '' } })
    await vi.waitFor(() => expect(router.state.location.search).toEqual({ status: 'OnboardingInProgress' }))
  })
})
