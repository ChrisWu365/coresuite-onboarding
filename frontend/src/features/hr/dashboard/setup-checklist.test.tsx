import { QueryClient } from '@tanstack/react-query'
import { act, fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { setupStatusKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const nothing = { contractTemplate: false, mandatoryHsDocument: false, site: false, firstCandidate: false }
const workforce = { active: 0, onboarding: 0, offboarding: 0, unassigned: 0 }
const overview = { workforce, onboarding: [], compliance: [], sites: [], unassigned: 0 }

function serve(setup: () => { status: number; body?: unknown }) {
  const paths: string[] = []
  mockApi((_, url) => {
    paths.push(url.pathname)
    if (url.pathname === '/api/admin/dashboard/setup') return setup()
    if (url.pathname === '/api/admin/dashboard/overview') return { status: 200, body: overview }
    return { status: 200, body: [] }
  })
  renderApp('/app')
  return paths
}
const card = () => screen.findByRole('region', { name: 'Set up your company' })

describe('set-up checklist', () => {
  it('AC-48.1 AC-48.2 lists the four steps with the count, and a done step has no link', async () => {
    serve(() => ({ status: 200, body: { ...nothing, contractTemplate: true } }))
    const region = within(await card())

    expect(region.getByText('1 of 4 done')).toBeTruthy()
    const items = region.getAllByRole('listitem')
    const titles = ['Add a contract template', 'Add a mandatory H&S document', 'Add a site', 'Invite your first candidate']
    expect(items.map((item) => titles.find((title) => item.textContent?.includes(title)))).toEqual(titles)
    expect(region.getByText('Done')).toBeTruthy()
    expect(region.queryByRole('link', { name: 'Go to contract templates' })).toBeNull()
    expect(region.getByRole('link', { name: 'Go to H&S documents' }).getAttribute('href')).toBe('/app/hs-documents')
    expect(region.getByRole('link', { name: 'Go to candidates' }).getAttribute('href')).toBe('/app/candidates')
    expect(region.getByRole('link', { name: 'Go to sites' }).getAttribute('href')).toBe('/app/sites')
  })

  it('AC-48.2 links the contract template step to the page where templates are added', async () => {
    serve(() => ({ status: 200, body: nothing }))
    const link = within(await card()).getByRole('link', { name: 'Go to contract templates' })
    expect(link.getAttribute('href')).toBe('/app/contracts')

    fireEvent.click(link)

    expect(await screen.findByRole('heading', { level: 1, name: 'Contract templates' })).toBeTruthy()
  })

  it('AC-48.4 brings the card back when a step is open again', async () => {
    const mounted = vi.spyOn(QueryClient.prototype, 'mount')
    const done = { contractTemplate: true, mandatoryHsDocument: true, site: true, firstCandidate: true }
    let body = done
    const paths = serve(() => ({ status: 200, body }))
    await screen.findByText('Active')
    await vi.waitFor(() => expect(paths).toContain('/api/admin/dashboard/setup'))
    expect(screen.queryByRole('region', { name: 'Set up your company' })).toBeNull()

    body = { ...done, site: false }
    await act(() => (mounted.mock.contexts[0] as QueryClient).invalidateQueries({ queryKey: setupStatusKey }))

    expect(within(await card()).getByText('3 of 4 done')).toBeTruthy()
    mounted.mockRestore()
  })

  it('AC-48.3 holds the invitation back while there is no contract template, and says who can add one', async () => {
    signInAs('Admin', ['candidates.read', 'candidates.manage'])
    serve(() => ({ status: 200, body: { ...nothing, site: null } }))
    const region = within(await card())

    // AC-48.1: the answers for templates and H&S are not null here, and those steps still do not show.
    expect(region.getByText('0 of 1 done')).toBeTruthy()
    expect(region.getByText('A contract template is needed first. An owner or admin can add it.')).toBeTruthy()
    expect(region.queryByRole('link')).toBeNull()
  })

  it('AC-48.4 shows no card once every step is done', async () => {
    const paths = serve(() => ({ status: 200, body: { contractTemplate: true, mandatoryHsDocument: true, site: true, firstCandidate: true } }))
    await screen.findByText('Active')
    await vi.waitFor(() => expect(paths).toContain('/api/admin/dashboard/setup'))
    expect(screen.queryByRole('region', { name: 'Set up your company' })).toBeNull()
  })

  it('AC-48.1 asks for nothing and shows no card to a member who may manage none of the areas', async () => {
    signInAs('Member')
    const paths = serve(() => ({ status: 200, body: nothing }))
    await screen.findByRole('heading', { name: 'Dashboard' })
    await vi.waitFor(() => expect(paths).toContain('/api/admin/dashboard/overview'))

    expect(paths).not.toContain('/api/admin/dashboard/setup')
    expect(screen.queryByText('Set up your company')).toBeNull()
  })

  it('AC-48.5 offers Retry in the card place while the rest of the dashboard works', async () => {
    let fail = true
    serve(() => (fail ? { status: 500 } : { status: 200, body: nothing }))
    const region = within(await card())
    expect(await region.findByText('Could not load the set-up steps.')).toBeTruthy()
    expect(screen.getByText('Onboarding', { selector: 'h2' })).toBeTruthy()

    fail = false
    fireEvent.click(region.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('0 of 4 done')).toBeTruthy()
  })
})
